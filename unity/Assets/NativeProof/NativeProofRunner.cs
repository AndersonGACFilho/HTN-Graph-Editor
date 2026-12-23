namespace HtnGraph.NativeProof
{
    using System;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.World;
    using UnityEngine;

    /// <summary>
    /// Player proof of #146 (compiled only with HTN_NATIVE_PROOF, set by NativeProofBuild): builds
    /// conformance fixture 01 with the native domain builder (ABI 4), plans it with a free-logic
    /// precondition, checks an [UnmanagedCallersOnly] callback, and logs one line with the result.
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
            var calls = 0;
            using var builder = new NativeDomainBuilder("Key Door", "key_door");
            var hasKey = builder.InternKey("has_key");
            foreach (var key in new[] { "at_key", "at_door", "door_open", "done" })
            {
                builder.InternKey(key);
            }

            builder.AddCustomConstraint("ensure_has_key.acquire_key pre", view =>
            {
                calls++;
                return view.IsBool(hasKey, false);
            });

            void Facts(NativeConditionListBuilder c, (string, bool)[] facts)
            {
                foreach (var (key, value) in facts)
                {
                    c.Is(key, WorldValue.FromBool(value));
                }
            }

            void Primitive(NativeMethodBuilder method, string id, (string, bool)[] pre, (string, bool)[] eff)
            {
                method.Action(id, id).Do("demo." + id).Condition(id + " pre", c => Facts(c, pre)).Effect(id + " eff", EffectType.PlanOnly, e =>
                {
                    foreach (var (key, value) in eff)
                    {
                        e.Set(key, WorldValue.FromBool(value));
                    }
                });
            }

            var escape = builder.Compound("escape", "escape");
            var hasKeyCompound = builder.Compound("ensure_has_key", "ensure_has_key");
            var doorOpen = builder.Compound("ensure_door_open", "ensure_door_open");
            var exit = escape.Method("escape.exit_through_open_door", "escape.exit_through_open_door")
                .Condition("escape.exit_through_open_door pre", c => Facts(c, new[] { ("done", false), ("door_open", true) }));
            Primitive(exit, "go_to_goal", new[] { ("door_open", true), ("done", false) }, new[] { ("done", true), ("at_door", false) });
            escape.Method("escape.prepare_and_exit", "escape.prepare_and_exit")
                .Condition("escape.prepare_and_exit pre", c => Facts(c, new[] { ("done", false), ("door_open", false) }))
                .Call("ensure_has_key").Call("ensure_door_open").UsePrimitive("go_to_goal");
            hasKeyCompound.Method("ensure_has_key.already_has_key", "ensure_has_key.already_has_key")
                .Condition("ensure_has_key.already_has_key pre", c => Facts(c, new[] { ("has_key", true) }));
            var acquire = hasKeyCompound.Method("ensure_has_key.acquire_key", "ensure_has_key.acquire_key").Condition("ensure_has_key.acquire_key pre");
            Primitive(acquire, "go_to_key", new[] { ("has_key", false) }, new[] { ("at_key", true), ("at_door", false) });
            Primitive(acquire, "pickup_key", new[] { ("at_key", true), ("has_key", false) }, new[] { ("has_key", true) });
            doorOpen.Method("ensure_door_open.already_open", "ensure_door_open.already_open")
                .Condition("ensure_door_open.already_open pre", c => Facts(c, new[] { ("door_open", true) }));
            var open = doorOpen.Method("ensure_door_open.open_door", "ensure_door_open.open_door")
                .Condition("ensure_door_open.open_door pre", c => Facts(c, new[] { ("door_open", false), ("has_key", true) }));
            Primitive(open, "go_to_door", new[] { ("has_key", true), ("door_open", false) }, new[] { ("at_door", true), ("at_key", false) });
            Primitive(open, "open_door", new[] { ("at_door", true), ("has_key", true), ("door_open", false) }, new[] { ("door_open", true) });

            using var domain = builder.Build();
            string[] plan;
            using (var state = new NativeWorldState(domain))
            using (var planner = new NativePlanner(domain))
            {
                for (var key = 0; key < domain.KeyCount; key++)
                {
                    state.Set(key, WorldValue.FromBool(false));
                }

                domain.TryGetCompound("escape", out var root);
                planner.Plan(state, new[] { NativeTaskRef.Compound(root) });
                plan = planner.Tasks.Select(domain.PrimitiveId).ToArray();
            }

            return (plan, calls);
        }

        private static bool UnmanagedCallersOnlyHonored()
        {
            var builder = HtnNative.BuilderCreate(Utf8("D"), null);
            var domain = IntPtr.Zero;
            try
            {
                delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, int> check = &RejectAll;
                HtnNative.BuilderAddConstraintCallback(builder, Utf8("Reject all"), 0, Utf8(string.Empty), 0, (IntPtr)check, IntPtr.Zero, out _);
                HtnNative.BuilderCompound(builder, Utf8("r"), null, out var root);
                HtnNative.BuilderMethod(builder, root, Utf8("gated"), null, out var gated);
                HtnNative.BuilderConditionNamed(builder, gated, Utf8("Reject all"));
                HtnNative.BuilderMethod(builder, root, Utf8("fallback"), null, out _);
                HtnNative.BuilderBuild(builder, out domain);
                HtnNative.DomainFindMethod(domain, Utf8("r.fallback"), out var fallback);
                var state = HtnNative.StateCreate(domain);
                var planner = HtnNative.PlannerCreate(domain, IntPtr.Zero, HtnNative.DefaultMaxDepth);
                HtnNative.Plan(planner, state, new[] { new HtnNativeTaskRef { Kind = 1, Index = 0 } }, 1, IntPtr.Zero);
                var records = new HtnNativeRecord[4];
                HtnNative.PlannerRecords(planner, records, records.Length, out var count);
                HtnNative.PlannerDestroy(planner);
                HtnNative.StateDestroy(state);
                return count == 1 && records[0].Method == fallback;
            }
            finally
            {
                HtnNative.DomainDestroy(domain);
                HtnNative.BuilderDestroy(builder);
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
