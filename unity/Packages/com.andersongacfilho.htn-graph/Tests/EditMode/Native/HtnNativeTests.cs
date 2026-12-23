namespace HtnGraph.Tests.Native
{
    using System;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using NUnit.Framework;

    /// <summary>Tests of the raw C ABI bindings: library loading and both callback forms.</summary>
    public unsafe class HtnNativeTests
    {
        /// <summary>The loaded library speaks the ABI version the bindings were written for.</summary>
        [Test]
        public void GetAbiVersion_LoadedLibrary_MatchesTheBindings()
        {
            Assert.That(HtnNative.GetAbiVersion(), Is.EqualTo(HtnNative.AbiVersion));
        }

        /// <summary>
        /// An <c>[UnmanagedCallersOnly]</c> function pointer also works as a free-logic constraint on
        /// Unity Mono: returning 0 makes the gated method infeasible, so the fallback method is chosen.
        /// </summary>
        [Test]
        public void BuilderAddConstraintCallback_UnmanagedCallersOnlyPointer_IsHonored()
        {
            using var builder = new NativeDomainBuilder("D");
            delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, int> check = &RejectAll;
            HtnNative.BuilderAddConstraintCallback(
                builder.Domain.BuilderHandle, Utf8("Reject all"), 0, Utf8(string.Empty), 0, (IntPtr)check, IntPtr.Zero, out _);
            var root = builder.Compound("r");
            root.Method("Gated", "r.gated").Condition("Reject all");
            root.Method("Fallback", "r.fallback");
            using var domain = builder.Build();
            using var state = new NativeWorldState(domain);
            using var planner = new NativePlanner(domain);
            planner.Plan(state, new[] { NativeTasks.Compound(domain, "r") });

            Assert.That(domain.MethodId(planner.Records[0].Method), Is.EqualTo("r.fallback"));
        }

        /// <summary>A free-logic precondition reads the simulated state, including planned effects.</summary>
        [Test]
        public void StateView_InsideFreeLogic_SeesEarlierEffects()
        {
            using var builder = new NativeDomainBuilder("D");
            var armed = builder.InternKey("armed");
            var seen = false;
            builder.AddCustomConstraint("Armed", view => seen = view.IsBool(armed, true));
            builder.Compound("Arm").Method("Arm").Action("arm").Effect("Arm", EffectType.PlanOnly, e => e.Set("armed", true));
            builder.Compound("fire").Method("Shoot", "fire.shoot").Condition("Armed");
            using var domain = builder.Build();
            using var state = new NativeWorldState(domain);
            using var planner = new NativePlanner(domain);
            planner.Plan(state, new[] { NativeTasks.Primitive(domain, "arm"), NativeTasks.Compound(domain, "fire") });

            Assert.That(seen, Is.True);
        }

        /// <summary>A raw callback returning a negative code fails the call with a message naming its constraint.</summary>
        [Test]
        public void BuilderAddConstraintCallback_NegativeCode_ThrowsNamingTheConstraint()
        {
            using var domain = new NativeDomain();
            delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, int> check = &FailWithThree;
            HtnNative.BuilderAddConstraintCallback(domain.BuilderHandle, Utf8("Gate"), 0, Utf8(string.Empty), 0, (IntPtr)check, IntPtr.Zero, out var gate);
            using var state = new NativeWorldState(domain);

            Assert.That(() => state.IsSatisfied(gate), Throws.InvalidOperationException.With.Message.EqualTo("Free-logic constraint 'Gate' failed with code -3."));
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

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        private static int FailWithThree(IntPtr state, IntPtr user, IntPtr context)
        {
            return -3;
        }
    }
}
