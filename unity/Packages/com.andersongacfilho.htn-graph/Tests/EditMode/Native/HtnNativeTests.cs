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
        public void DomainAddConstraintCallback_UnmanagedCallersOnlyPointer_IsHonored()
        {
            using var domain = new NativeDomain();
            var root = domain.AddCompound("r");
            var gated = domain.AddMethod(root, "r.gated");
            var fallback = domain.AddMethod(root, "r.fallback");
            delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, int> check = &RejectAll;
            HtnNative.DomainAddConstraintCallback(
                domain.Handle, Utf8("Reject all"), 0, Utf8(string.Empty), 0, (IntPtr)check, IntPtr.Zero, out var gate);
            domain.AddMethodConstraint(gated, gate);
            using var state = new NativeWorldState(domain);
            using var planner = new NativePlanner(domain);
            planner.Plan(state, new[] { root });

            Assert.That(planner.Records[0].Method, Is.EqualTo(fallback));
        }

        /// <summary>A free-logic precondition reads the simulated state, including planned effects.</summary>
        [Test]
        public void StateView_InsideFreeLogic_SeesEarlierEffects()
        {
            using var domain = new NativeDomain();
            var armed = domain.InternKey("armed");
            var arm = domain.AddPrimitive("arm");
            domain.AddPrimitiveEffectSet(arm, domain.AddEffectSet("Arm", EffectType.PlanOnly, e => e.Set("armed", true)));
            var fire = domain.AddCompound("fire");
            var shoot = domain.AddMethod(fire, "fire.shoot");
            var seen = false;
            domain.AddMethodConstraint(shoot, domain.AddCustomConstraint("Armed", view => seen = view.IsBool(armed, true)));
            using var state = new NativeWorldState(domain);
            using var planner = new NativePlanner(domain);
            planner.Plan(state, new[] { arm, fire });

            Assert.That(seen, Is.True);
        }

        /// <summary>A raw callback returning a negative code fails the call with a message naming its constraint.</summary>
        [Test]
        public void DomainAddConstraintCallback_NegativeCode_ThrowsNamingTheConstraint()
        {
            using var domain = new NativeDomain();
            delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, int> check = &FailWithThree;
            HtnNative.DomainAddConstraintCallback(domain.Handle, Utf8("Gate"), 0, Utf8(string.Empty), 0, (IntPtr)check, IntPtr.Zero, out var gate);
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
