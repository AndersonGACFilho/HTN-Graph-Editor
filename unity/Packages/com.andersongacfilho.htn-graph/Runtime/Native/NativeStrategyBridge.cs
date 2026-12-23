namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;
    using HtnGraph.Planning;

    /// <summary>
    /// Runs any C# core <see cref="IMethodSelectionStrategy"/> as a native callback strategy (ADR 0002,
    /// decision 3): the native core calls it once per expansion with the compound, the feasible methods,
    /// the depth and a read-only view of the simulated state, and checks that its order is a permutation
    /// (<see cref="MethodOrderingException"/> with the C# planner's message otherwise). Native indices are
    /// matched by ID with the tasks and methods of a C# core domain, which the strategy receives.
    /// </summary>
    public sealed class NativeStrategyBridge : NativeStrategy
    {
        private GCHandle _registration;

        /// <summary>Wraps <paramref name="strategy"/>; <paramref name="domain"/> holds the compounds and methods it receives.</summary>
        /// <param name="strategy">The managed strategy; its type name appears in the method-ordering message.</param>
        /// <param name="domain">A C# core domain with the same compound and method IDs as the native domains it orders.</param>
        /// <exception cref="ArgumentNullException">strategy or domain is null.</exception>
        /// <exception cref="OutOfMemoryException">The native side could not allocate it.</exception>
        public NativeStrategyBridge(IMethodSelectionStrategy strategy, HtnGraph.Domain.Domain domain)
            : this(GCHandle.Alloc(new StrategyRegistration(
                strategy ?? throw new ArgumentNullException(nameof(strategy)),
                domain ?? throw new ArgumentNullException(nameof(domain)))), strategy.GetType().Name)
        {
        }

        private NativeStrategyBridge(GCHandle registration, string name)
            : base(Create(registration, name))
        {
            _registration = registration;
        }

        /// <inheritdoc/>
        private protected override void ReleaseRegistrations()
        {
            _registration.Free();
        }

        private static IntPtr Create(GCHandle registration, string name)
        {
            var handle = HtnNative.StrategyCreateCallback(NativeValues.Utf8(name), StrategyCallbacks.OrderPointer, GCHandle.ToIntPtr(registration));
            if (handle == IntPtr.Zero)
            {
                registration.Free();
            }

            return handle;
        }
    }
}
