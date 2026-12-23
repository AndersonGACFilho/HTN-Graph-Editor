namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.ExceptionServices;
    using System.Runtime.InteropServices;
    using HtnGraph.Execution;
    using HtnGraph.World;

    /// <summary>
    /// The native core's two-level plan validation (#20, ABI 7) on native indices, with the C# core's
    /// <c>PlanValidator</c> API: the remaining plan is walked once on a simulated state, the methods opening at
    /// each position checked (opened ones by their invariants only) before the primitive's preconditions. The
    /// native validator is stateless; this wrapper holds the native result buffers it reuses, so it serves one
    /// call at a time (one per agent). Creating it builds the domain when it is not built yet; dispose it before
    /// the domain.
    /// </summary>
    public sealed class NativePlanValidator : IDisposable
    {
        private const int InitialCapacity = 16;

        private readonly NativeDomain _domain;
        private readonly PlanCallSink _sink = new PlanCallSink();
        private GCHandle _sinkHandle;
        private IntPtr _handle;
        private int[] _tasks = new int[InitialCapacity];
        private HtnNativeRecord[] _records = new HtnNativeRecord[InitialCapacity];
        private int[] _opened = new int[InitialCapacity];

        /// <summary>Creates a validator of plans and states of <paramref name="domain"/>.</summary>
        /// <param name="domain">The domain.</param>
        /// <exception cref="ArgumentNullException">domain is null.</exception>
        public NativePlanValidator(NativeDomain domain)
        {
            _domain = domain ?? throw new ArgumentNullException(nameof(domain));
            _handle = HtnNative.ValidationCreate(domain.Retain());
            if (_handle == IntPtr.Zero)
            {
                domain.Release();
                throw new OutOfMemoryException("The native HTN core is out of memory.");
            }

            _sinkHandle = GCHandle.Alloc(_sink);
        }

        /// <summary>The domain the validator checks plans of.</summary>
        public NativeDomain Domain => _domain;

        /// <summary>Validates the remaining tasks and records of <paramref name="plan"/> starting from <paramref name="state"/>.</summary>
        /// <param name="plan">A plan of the validator's domain.</param>
        /// <param name="state">A state of the domain; never written.</param>
        /// <returns>The outcome with the first violation, if any.</returns>
        /// <exception cref="ArgumentNullException">plan or state is null.</exception>
        /// <exception cref="ArgumentException">The plan or the state belongs to another domain.</exception>
        /// <remarks>Condition, effect and free-logic exceptions propagate as from the C# validator.</remarks>
        public NativePlanValidation Validate(NativeExecutablePlan plan, NativeWorldState state)
        {
            return Validate(plan, state, null);
        }

        /// <summary>Validates remaining tasks and rebased records (with their opened flags) starting from <paramref name="state"/>.</summary>
        /// <param name="remainingTasks">Primitive ids not yet executed, current first.</param>
        /// <param name="remainingDecompositions">Records rebased on <paramref name="remainingTasks"/>, with opened flags.</param>
        /// <param name="state">A state of the domain; never written.</param>
        /// <returns>The outcome with the first violation, if any.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A record spans beyond the remaining tasks (the C# message).</exception>
        /// <exception cref="ArgumentException">The state belongs to another domain, or an index is outside the domain.</exception>
        public NativePlanValidation Validate(IReadOnlyList<int> remainingTasks, IReadOnlyList<NativeDecomposition> remainingDecompositions, NativeWorldState state)
        {
            return Validate(remainingTasks, remainingDecompositions, state, null);
        }

        /// <summary>Destroys the native validation.</summary>
        public void Dispose()
        {
            if (_handle == IntPtr.Zero)
            {
                return;
            }

            HtnNative.ValidationDestroy(_handle);
            _handle = IntPtr.Zero;
            _sinkHandle.Free();
            _domain.Release();
        }

        /// <summary>As <see cref="Validate(NativeExecutablePlan, NativeWorldState)"/>; the violation's state is written over a copy of <paramref name="outside"/> when given.</summary>
        internal NativePlanValidation Validate(NativeExecutablePlan plan, NativeWorldState state, IReadOnlyWorldState outside)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            Check(state, plan.Domain);
            var handle = Live();
            return Finish(HtnNative.ValidatePlan(handle, plan.Handle, state.Handle, Context), handle, outside);
        }

        /// <summary>As the public overload; the violation's state is written over a copy of <paramref name="outside"/> when given.</summary>
        internal NativePlanValidation Validate(
            IReadOnlyList<int> remainingTasks, IReadOnlyList<NativeDecomposition> remainingDecompositions, NativeWorldState state, IReadOnlyWorldState outside)
        {
            if (remainingTasks == null)
            {
                throw new ArgumentNullException(nameof(remainingTasks));
            }

            if (remainingDecompositions == null)
            {
                throw new ArgumentNullException(nameof(remainingDecompositions));
            }

            Check(state, _domain);
            var handle = Live();
            if (_tasks.Length < remainingTasks.Count)
            {
                _tasks = new int[remainingTasks.Count];
            }

            for (var i = 0; i < remainingTasks.Count; i++)
            {
                _tasks[i] = remainingTasks[i];
            }

            if (_records.Length < remainingDecompositions.Count)
            {
                _records = new HtnNativeRecord[remainingDecompositions.Count];
                _opened = new int[remainingDecompositions.Count];
            }

            for (var i = 0; i < remainingDecompositions.Count; i++)
            {
                var d = remainingDecompositions[i];
                _records[i] = new HtnNativeRecord { Method = d.Method, Compound = d.Compound, Start = d.Start, End = d.End, Depth = d.Depth };
                _opened[i] = d.Opened ? 1 : 0;
            }

            var status = HtnNative.ValidateRemaining(handle, _tasks, remainingTasks.Count, _records, _opened, remainingDecompositions.Count, state.Handle, Context);
            return Finish(status, handle, outside);
        }

        private IntPtr Context => GCHandle.ToIntPtr(_sinkHandle);

        private void Check(NativeWorldState state, NativeDomain domain)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (!ReferenceEquals(domain, _domain) || !ReferenceEquals(state.Domain, _domain))
            {
                throw new ArgumentException("The plan and the state must belong to the validator's domain.", nameof(state));
            }
        }

        private NativePlanValidation Finish(int status, IntPtr handle, IReadOnlyWorldState outside)
        {
            var captured = _sink.Take();
            if (status < 0)
            {
                if (captured != null)
                {
                    ExceptionDispatchInfo.Capture(captured).Throw();
                }

                HtnNative.ValidationLastError(handle, out var error);
                var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                    => HtnNative.ValidationLastErrorMessage(handle, buffer, capacity, out length));
                throw NativeErrors.ForStatus(status, error, message, _domain, null);
            }

            return ReadViolation(_domain, handle, outside);
        }

        /// <summary>
        /// Reads the outcome held by a native validation handle (of this or another wrapper, for example an agent's
        /// validation buffer); the violation's state is written over a copy of <paramref name="outside"/> when given.
        /// </summary>
        internal static NativePlanValidation ReadViolation(NativeDomain domain, IntPtr handle, IReadOnlyWorldState outside)
        {
            if (HtnNative.ValidationViolation(handle, out var violation) != 1)
            {
                return NativePlanValidation.Valid;
            }

            var state = HtnNative.ValidationState(handle);
            var entries = new HtnNativeUnsatisfied[violation.ConditionCount];
            HtnNative.ValidationConditions(handle, entries, entries.Length, out _);
            var conditions = new List<NativeUnsatisfiedCondition>(entries.Length);
            var domainHandle = domain.Handle;
            foreach (var entry in entries)
            {
                var copy = entry;
                var text = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                    => HtnNative.UnsatisfiedTextUtf8(domainHandle, state, ref copy, buffer, capacity, out length));
                conditions.Add(new NativeUnsatisfiedCondition(
                    entry.Constraint,
                    entry.Condition,
                    entry.Key >= 0 ? domain.KeyName(entry.Key) : null,
                    entry.HasActual == 1 ? NativeValues.FromNative(entry.Actual, state) : (WorldValue?)null,
                    text));
            }

            var keys = new int[violation.KeyCount];
            HtnNative.ValidationKeys(handle, keys, keys.Length, out _);
            var names = new List<string>(keys.Length);
            foreach (var key in keys)
            {
                names.Add(domain.KeyName(key));
            }

            return new NativePlanValidation(new NativePlanViolation(
                (PlanViolationKind)violation.Kind,
                violation.PlanIndex,
                NativeStates.ToManaged(domain, state, outside),
                violation.ReplanTarget,
                violation.Method,
                violation.Task,
                conditions,
                names));
        }

        private IntPtr Live()
        {
            if (_handle == IntPtr.Zero)
            {
                throw new ObjectDisposedException(nameof(NativePlanValidator));
            }

            return _handle;
        }
    }
}
