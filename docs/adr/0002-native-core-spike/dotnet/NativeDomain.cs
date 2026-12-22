namespace SpikeBench
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;

    /// <summary>
    /// The C# adapter over libhtnspike: builds the key-door domain through the C ABI, owns the
    /// native handles, and plans into a reusable managed buffer (no per-plan managed allocation).
    /// </summary>
    public sealed unsafe class NativeDomain : IDisposable
    {
        private readonly List<IntPtr> _checks = new List<IntPtr>();
        private readonly Dictionary<string, int> _keys = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly int[] _roots;
        private readonly int[] _out = new int[64];

        /// <summary>0: data conditions; 1: acquire_key precondition is a C# callback; 2: every method precondition is.</summary>
        public NativeDomain(int mode)
        {
            DomainHandle = Native.htn_domain_create();
            foreach (var key in new[] { "has_key", "at_key", "at_door", "door_open", "done" })
            {
                _keys[key] = Native.WithUtf8(key, p => Native.htn_intern_key(DomainHandle, (byte*)p));
            }

            int Prim(string id, (string, bool)[] pre, (string, bool)[] eff)
            {
                var t = Native.WithUtf8(id, p => Native.htn_add_primitive(DomainHandle, (byte*)p));
                foreach (var c in pre)
                {
                    Check(Native.htn_primitive_add_condition(DomainHandle, t, _keys[c.Item1], 0, HtnValue.Bool(c.Item2)));
                }

                foreach (var e in eff)
                {
                    Check(Native.htn_primitive_add_effect(DomainHandle, t, _keys[e.Item1], 0, HtnValue.Bool(e.Item2)));
                }

                TaskNames.Add(id);
                return t;
            }

            var goToKey = Prim("go_to_key", new[] { ("has_key", false) }, new[] { ("at_key", true), ("at_door", false) });
            var pickupKey = Prim("pickup_key", new[] { ("at_key", true), ("has_key", false) }, new[] { ("has_key", true) });
            var goToDoor = Prim("go_to_door", new[] { ("has_key", true), ("door_open", false) }, new[] { ("at_door", true), ("at_key", false) });
            var openDoor = Prim("open_door", new[] { ("at_door", true), ("has_key", true), ("door_open", false) }, new[] { ("door_open", true) });
            var goToGoal = Prim("go_to_goal", new[] { ("door_open", true), ("done", false) }, new[] { ("done", true), ("at_door", false) });

            int Comp(string id)
            {
                TaskNames.Add(id);
                return Native.WithUtf8(id, p => Native.htn_add_compound(DomainHandle, (byte*)p));
            }

            var escape = Comp("escape");
            var ensureHasKey = Comp("ensure_has_key");
            var ensureDoorOpen = Comp("ensure_door_open");

            void M(int compound, string id, (string, bool)[] pre, params int[] subtasks)
            {
                var m = Native.WithUtf8(id, p => Native.htn_add_method(DomainHandle, compound, (byte*)p));
                if (mode == 2 || (mode == 1 && id == "ensure_has_key.acquire_key"))
                {
                    var check = (BoolCheck*)NativeMemory.AllocZeroed((nuint)sizeof(BoolCheck));
                    check->Count = pre.Length;
                    for (var i = 0; i < pre.Length; i++)
                    {
                        check->Keys[i] = _keys[pre[i].Item1];
                        check->Expected[i] = pre[i].Item2 ? 1 : 0;
                    }

                    _checks.Add((IntPtr)check);
                    Check(Native.htn_method_add_callback_condition(DomainHandle, m, &Callbacks.CheckBools, (IntPtr)check));
                }
                else
                {
                    foreach (var c in pre)
                    {
                        Check(Native.htn_method_add_condition(DomainHandle, m, _keys[c.Item1], 0, HtnValue.Bool(c.Item2)));
                    }
                }

                foreach (var s in subtasks)
                {
                    Check(Native.htn_method_add_subtask(DomainHandle, m, s));
                }
            }

            M(escape, "escape.exit_through_open_door", new[] { ("done", false), ("door_open", true) }, goToGoal);
            M(escape, "escape.prepare_and_exit", new[] { ("done", false), ("door_open", false) }, ensureHasKey, ensureDoorOpen, goToGoal);
            M(ensureHasKey, "ensure_has_key.already_has_key", new[] { ("has_key", true) });
            M(ensureHasKey, "ensure_has_key.acquire_key", new[] { ("has_key", false) }, goToKey, pickupKey);
            M(ensureDoorOpen, "ensure_door_open.already_open", new[] { ("door_open", true) });
            M(ensureDoorOpen, "ensure_door_open.open_door", new[] { ("door_open", false), ("has_key", true) }, goToDoor, openDoor);

            _roots = new[] { escape };
            StateHandle = Native.htn_state_create(DomainHandle);
            foreach (var key in _keys.Values)
            {
                Check(Native.htn_state_set(StateHandle, key, HtnValue.Bool(false)));
            }

            PlannerHandle = Native.htn_planner_create(DomainHandle, 64);
        }

        public IntPtr DomainHandle { get; }

        public IntPtr StateHandle { get; }

        public IntPtr PlannerHandle { get; }

        /// <summary>Task names indexed by native task id.</summary>
        public List<string> TaskNames { get; } = new List<string>();

        /// <summary>The plan buffer written by the last Plan call.</summary>
        public int[] Output => _out;

        /// <summary>Total callback invocations across this domain's callbacks.</summary>
        public long CallbackCalls
        {
            get
            {
                long total = 0;
                foreach (var c in _checks)
                {
                    total += ((BoolCheck*)c)->Calls;
                }

                return total;
            }
        }

        /// <summary>Plans from the initial state; returns the task count (plan in Output).</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public int Plan()
        {
            int count;
            int status;
            fixed (int* roots = _roots)
            fixed (int* output = _out)
            {
                status = Native.htn_plan(PlannerHandle, StateHandle, roots, _roots.Length, output, _out.Length, &count);
            }

            if (status != 0)
            {
                throw new InvalidOperationException("htn_plan failed with status " + status);
            }

            return count;
        }

        public void Dispose()
        {
            Native.htn_planner_destroy(PlannerHandle);
            Native.htn_state_destroy(StateHandle);
            Native.htn_domain_destroy(DomainHandle);
            foreach (var c in _checks)
            {
                NativeMemory.Free((void*)c);
            }
        }

        private static void Check(int status)
        {
            if (status < 0)
            {
                throw new InvalidOperationException("native call failed with " + status);
            }
        }
    }

    /// <summary>Managed free-logic callbacks invoked from C++ (reverse P/Invoke).</summary>
    public static unsafe class Callbacks
    {
        /// <summary>Equivalent of the data precondition: every key is a Bool equal to the expected value.</summary>
        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        public static int CheckBools(IntPtr state, IntPtr user)
        {
            var c = (BoolCheck*)user;
            c->Calls++;
            for (var i = 0; i < c->Count; i++)
            {
                int v;
                if (Native.htn_state_get_bool(state, c->Keys[i], &v) == 0 || v != c->Expected[i])
                {
                    return 0;
                }
            }

            return 1;
        }

        /// <summary>Empty reverse callback for the round-trip micro benchmark.</summary>
        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        public static int Empty(IntPtr state, IntPtr user)
        {
            return 1;
        }
    }
}
