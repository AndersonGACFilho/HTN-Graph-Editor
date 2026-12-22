namespace HtnGraph.NativeProof
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.World;
    using UnityEngine;

    /// <summary>
    /// Player proof of #146 (compiled only with HTN_NATIVE_PROOF, set by NativeProofBuild): plans
    /// conformance fixture 01 through the native core with a free-logic precondition, checks an
    /// [UnmanagedCallersOnly] callback, and logs one line with the result.
    /// </summary>
    public static unsafe class NativeProofRunner
    {
        /// <summary>Prefix of the result line in the player log or browser console.</summary>
        public const string LogPrefix = "HTN native proof";

        private static readonly string[] ExpectedPlan = { "go_to_key", "pickup_key", "go_to_door", "open_door", "go_to_goal" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Run()
        {
            try
            {
                var (plan, calls) = PlanFixture01();
                var uco = UnmanagedCallersOnlyHonored();
                var matches = plan.SequenceEqual(ExpectedPlan);
                var line = LogPrefix + (matches && calls == 1 && uco ? " OK" : " FAILED") + ": backend=" + Backend()
                    + " plan=" + string.Join(",", plan) + " matchesFixture=" + matches + " freeLogicCalls=" + calls
                    + " unmanagedCallersOnly=" + uco;
                Debug.Log(line);
            }
            catch (Exception exception)
            {
                Debug.LogError(LogPrefix + " FAILED: " + exception);
            }
        }

        private static string Backend()
        {
#if ENABLE_IL2CPP
            return "IL2CPP";
#else
            return "Mono";
#endif
        }

        private static (string[] Plan, int Calls) PlanFixture01()
        {
            using var domain = new NativeDomain();
            var keys = new Dictionary<string, int>();
            foreach (var key in new[] { "has_key", "at_key", "at_door", "door_open", "done" })
            {
                keys[key] = domain.InternKey(key);
            }

            var tasks = new Dictionary<string, int>();
            int Facts(string name, (string, bool)[] facts)
            {
                return domain.AddConstraint(name, c =>
                {
                    foreach (var (key, value) in facts)
                    {
                        c.Is(key, WorldValue.FromBool(value));
                    }
                });
            }

            void Primitive(string id, (string, bool)[] pre, (string, bool)[] eff)
            {
                var task = tasks[id] = domain.AddPrimitive(id);
                domain.AddPrimitiveConstraint(task, Facts(id + " pre", pre));
                domain.AddPrimitiveEffectSet(task, domain.AddEffectSet(id + " eff", EffectType.PlanOnly, e =>
                {
                    foreach (var (key, value) in eff)
                    {
                        e.Set(key, WorldValue.FromBool(value));
                    }
                }));
            }

            Primitive("go_to_key", new[] { ("has_key", false) }, new[] { ("at_key", true), ("at_door", false) });
            Primitive("pickup_key", new[] { ("at_key", true), ("has_key", false) }, new[] { ("has_key", true) });
            Primitive("go_to_door", new[] { ("has_key", true), ("door_open", false) }, new[] { ("at_door", true), ("at_key", false) });
            Primitive("open_door", new[] { ("at_door", true), ("has_key", true), ("door_open", false) }, new[] { ("door_open", true) });
            Primitive("go_to_goal", new[] { ("door_open", true), ("done", false) }, new[] { ("done", true), ("at_door", false) });
            foreach (var compound in new[] { "escape", "ensure_has_key", "ensure_door_open" })
            {
                tasks[compound] = domain.AddCompound(compound);
            }

            var calls = 0;
            void Method(string id, (string, bool)[] pre, bool freeLogic, params string[] subtasks)
            {
                var method = domain.AddMethod(tasks[id.Substring(0, id.IndexOf('.'))], id);
                domain.AddMethodConstraint(method, freeLogic
                    ? domain.AddCustomConstraint(id + " pre", view =>
                    {
                        calls++;
                        return view.IsBool(keys["has_key"], false);
                    })
                    : Facts(id + " pre", pre));

                foreach (var subtask in subtasks)
                {
                    domain.AddSubtask(method, tasks[subtask]);
                }
            }

            Method("escape.exit_through_open_door", new[] { ("done", false), ("door_open", true) }, false, "go_to_goal");
            Method("escape.prepare_and_exit", new[] { ("done", false), ("door_open", false) }, false, "ensure_has_key", "ensure_door_open", "go_to_goal");
            Method("ensure_has_key.already_has_key", new[] { ("has_key", true) }, false);
            Method("ensure_has_key.acquire_key", new[] { ("has_key", false) }, true, "go_to_key", "pickup_key");
            Method("ensure_door_open.already_open", new[] { ("door_open", true) }, false);
            Method("ensure_door_open.open_door", new[] { ("door_open", false), ("has_key", true) }, false, "go_to_door", "open_door");

            string[] plan;
            using (var state = new NativeWorldState(domain))
            using (var planner = new NativePlanner(domain))
            {
                foreach (var key in keys.Values)
                {
                    state.Set(key, WorldValue.FromBool(false));
                }

                planner.Plan(state, new[] { tasks["escape"] });
                plan = planner.Tasks.Select(domain.TaskId).ToArray();
            }

            return (plan, calls);
        }

        private static bool UnmanagedCallersOnlyHonored()
        {
            var domain = HtnNative.DomainCreate();
            try
            {
                HtnNative.DomainAddCompound(domain, Utf8("r"), out var root);
                HtnNative.DomainAddMethod(domain, root, Utf8("r.gated"), out var gated);
                HtnNative.DomainAddMethod(domain, root, Utf8("r.fallback"), out var fallback);
                delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, int> check = &RejectAll;
                HtnNative.DomainAddConstraintCallback(domain, Utf8("Reject all"), 0, Utf8(string.Empty), 0, (IntPtr)check, IntPtr.Zero, out var gate);
                HtnNative.MethodAddConstraint(domain, gated, gate);
                var state = HtnNative.StateCreate(domain);
                var planner = HtnNative.PlannerCreate(domain, HtnNative.DefaultMaxDepth);
                HtnNative.Plan(planner, state, new[] { root }, 1, IntPtr.Zero);
                var records = new HtnNativeRecord[4];
                HtnNative.PlannerRecords(planner, records, records.Length, out var count);
                HtnNative.PlannerDestroy(planner);
                HtnNative.StateDestroy(state);
                return count == 1 && records[0].Method == fallback;
            }
            finally
            {
                HtnNative.DomainDestroy(domain);
            }
        }

        private static byte[] Utf8(string text)
        {
            var bytes = new byte[text.Length + 1];
            System.Text.Encoding.ASCII.GetBytes(text, 0, text.Length, bytes, 0);
            return bytes;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        private static int RejectAll(IntPtr state, IntPtr user, IntPtr context)
        {
            return 0;
        }
    }
}
