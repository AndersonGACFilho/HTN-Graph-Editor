namespace HtnGraph.Tests.Native
{
    using System;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.World;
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
        /// An <c>[UnmanagedCallersOnly]</c> function pointer also works as free logic on Unity Mono:
        /// returning 0 makes the gated method infeasible, so the fallback method is chosen.
        /// </summary>
        [Test]
        public void MethodAddCallback_UnmanagedCallersOnlyPointer_IsHonored()
        {
            using var domain = new NativeDomain();
            var root = domain.AddCompound("r");
            var gated = domain.AddMethod(root, "r.gated");
            var fallback = domain.AddMethod(root, "r.fallback");
            delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, int> check = &RejectAll;
            HtnNative.MethodAddCallback(domain.Handle, gated, (IntPtr)check, IntPtr.Zero);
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
            domain.AddPrimitiveEffect(arm, armed, EffectOperator.Set, WorldValue.FromBool(true));
            var fire = domain.AddCompound("fire");
            var shoot = domain.AddMethod(fire, "fire.shoot");
            var seen = false;
            domain.AddMethodFreeLogic(shoot, view => seen = view.IsBool(armed, true));
            using var state = new NativeWorldState(domain);
            using var planner = new NativePlanner(domain);
            planner.Plan(state, new[] { arm, fire });

            Assert.That(seen, Is.True);
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        private static int RejectAll(IntPtr state, IntPtr user, IntPtr context)
        {
            return 0;
        }
    }
}
