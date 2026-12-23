namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>
    /// The C# core's <see cref="PlanValidator"/> API with the validation in the native core (#66): plans of a
    /// C# domain are matched by ID with its native counterpart, an <see cref="ExecutablePlan"/> becomes a
    /// <see cref="NativeExecutablePlan"/> at the same cursor, the state is copied for the keys the native
    /// domain knows, and the native outcome comes back as a <see cref="PlanValidation"/> of the C# domain's
    /// compounds, methods and constraints. Single owner (it reuses one native validation); dispose it to
    /// release the native handles. The agent still validates with the C# core until #68.
    /// </summary>
    public sealed class NativeCorePlanValidator : IDisposable
    {
        private readonly NativeDomain _native;
        private readonly bool _ownsDomain;
        private readonly NativePlanValidator _validator;
        private readonly CompoundTask[] _compounds;
        private readonly Method[] _methods;
        private readonly Constraint[] _constraints;
        private bool _disposed;

        /// <summary>Creates a validator over a C# core domain and its native counterpart, which it does not own.</summary>
        /// <param name="domain">The domain.</param>
        /// <param name="nativeDomain">The native domain with the same IDs (for example <see cref="NativeCorePlanner.NativeDomain"/>), or null to mirror <paramref name="domain"/> into one the validator owns.</param>
        /// <exception cref="ArgumentNullException">domain is null.</exception>
        /// <exception cref="NotSupportedException">The domain holds C# free logic.</exception>
        public NativeCorePlanValidator(HtnGraph.Domain.Domain domain, NativeDomain nativeDomain = null)
        {
            Domain = domain ?? throw new ArgumentNullException(nameof(domain));
            _ownsDomain = nativeDomain == null;
            _native = nativeDomain ?? NativeDomainBuilder.BuildFrom(domain);
            try
            {
                _validator = new NativePlanValidator(_native);
                _compounds = NativeCorePlanner.Lookup(_native.CompoundCount, _native.CompoundId, id => domain.TryGetCompound(id, out var task) ? task : null);
                _methods = NativeCorePlanner.Lookup(_native.MethodCount, _native.MethodId, id => domain.TryGetMethod(id, out var method) ? method : null);
                var byName = NativeCorePlanner.ConstraintsByName(domain);
                _constraints = NativeCorePlanner.Lookup(_native.ConstraintCount, id => _native.ConstraintAt(id).Name, name => byName.TryGetValue(name, out var constraint) ? constraint : null);
            }
            catch
            {
                Release();
                throw;
            }
        }

        /// <summary>Domain whose plans the validator checks.</summary>
        public HtnGraph.Domain.Domain Domain { get; }

        /// <summary>The native counterpart of <see cref="Domain"/>.</summary>
        public NativeDomain NativeDomain => _native;

        /// <summary>Validates remaining tasks and rebased records starting from <paramref name="state"/>, as <see cref="PlanValidator"/> does.</summary>
        /// <param name="remainingTasks">Tasks not yet executed, current first.</param>
        /// <param name="remainingDecompositions">Records rebased on <paramref name="remainingTasks"/>, with opened flags.</param>
        /// <param name="state">State the remaining plan starts from; never written.</param>
        /// <returns>The outcome with the first violation, if any.</returns>
        /// <exception cref="ArgumentNullException">An argument or list element is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A record spans beyond the remaining tasks.</exception>
        /// <exception cref="ArgumentException">A task, method or compound is not in the native domain.</exception>
        public PlanValidation Validate(IReadOnlyList<PrimitiveTask> remainingTasks, IReadOnlyList<MethodDecomposition> remainingDecompositions, IReadOnlyWorldState state)
        {
            CheckElements(remainingTasks, nameof(remainingTasks));
            CheckElements(remainingDecompositions, nameof(remainingDecompositions));
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            Live();
            var tasks = Primitives(remainingTasks, nameof(remainingTasks));
            var records = new List<NativeDecomposition>(remainingDecompositions.Count);
            foreach (var record in remainingDecompositions)
            {
                records.Add(new NativeDecomposition(
                    MethodIndex(record.Method, nameof(remainingDecompositions)),
                    CompoundIndex(record.CompoundTask, nameof(remainingDecompositions)),
                    record.StartIndex,
                    record.EndIndex,
                    record.Depth,
                    Array.Empty<int>(),
                    0,
                    record.Opened));
            }

            using var native = NativeStates.ToNative(_native, state);
            return ToManaged(_validator.Validate(tasks, records, native, state), remainingTasks);
        }

        /// <summary>Validates <see cref="ExecutablePlan.RemainingTasks"/> and <see cref="ExecutablePlan.RemainingDecompositions"/> through a native plan at the same cursor.</summary>
        /// <param name="plan">The executable plan.</param>
        /// <param name="state">State the remaining plan starts from; never written.</param>
        /// <returns>The outcome with the first violation, if any.</returns>
        /// <exception cref="ArgumentNullException">plan or state is null.</exception>
        /// <exception cref="ArgumentException">A task, method or compound is not in the native domain.</exception>
        public PlanValidation Validate(ExecutablePlan plan, IReadOnlyWorldState state)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            using var nativePlan = ToNative(plan);
            using var native = NativeStates.ToNative(_native, state);
            return ToManaged(_validator.Validate(nativePlan, native, state), plan.RemainingTasks);
        }

        /// <summary>The native counterpart of <paramref name="plan"/>: the same tasks and records (matched by ID), at the same cursor.</summary>
        /// <param name="plan">The executable plan.</param>
        /// <returns>The native plan; dispose it before the native domain.</returns>
        /// <exception cref="ArgumentNullException">plan is null.</exception>
        /// <exception cref="ArgumentException">A task, method or compound is not in the native domain.</exception>
        public NativeExecutablePlan ToNative(ExecutablePlan plan)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            Live();
            var records = new List<NativeDecomposition>(plan.Decompositions.Count);
            foreach (var record in plan.Decompositions)
            {
                var candidates = new int[record.Candidates.Count];
                for (var i = 0; i < candidates.Length; i++)
                {
                    candidates[i] = MethodIndex(record.Candidates[i], nameof(plan));
                }

                records.Add(new NativeDecomposition(
                    MethodIndex(record.Method, nameof(plan)),
                    CompoundIndex(record.CompoundTask, nameof(plan)),
                    record.StartIndex,
                    record.EndIndex,
                    record.Depth,
                    candidates,
                    record.Failed.Count));
            }

            var native = new NativeExecutablePlan(_native, Primitives(plan.Tasks, nameof(plan)), records);
            try
            {
                for (var i = 0; i < plan.ExecutedCount; i++)
                {
                    native = Replace(native, native.Advance());
                }

                if (plan.CurrentStarted)
                {
                    native = Replace(native, native.StartCurrent());
                }
            }
            catch
            {
                native.Dispose();
                throw;
            }

            return native;
        }

        /// <summary>Destroys the native validation, and the native domain when the validator made it.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Release();
        }

        private static void CheckElements<T>(IReadOnlyList<T> items, string name)
            where T : class
        {
            if (items == null)
            {
                throw new ArgumentNullException(name);
            }

            foreach (var item in items)
            {
                if (item == null)
                {
                    throw new ArgumentNullException(name);
                }
            }
        }

        private static NativeExecutablePlan Replace(NativeExecutablePlan old, NativeExecutablePlan next)
        {
            old.Dispose();
            return next;
        }

        private void Release()
        {
            _validator?.Dispose();
            if (_ownsDomain)
            {
                _native?.Dispose();
            }
        }

        private void Live()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(NativeCorePlanValidator));
            }
        }

        private int[] Primitives(IReadOnlyList<PrimitiveTask> tasks, string name)
        {
            var indices = new int[tasks.Count];
            for (var i = 0; i < indices.Length; i++)
            {
                indices[i] = _native.TryGetPrimitive(tasks[i].Id, out var primitive)
                    ? primitive
                    : throw new ArgumentException("Primitive '" + tasks[i].Id + "' is not in the native domain.", name);
            }

            return indices;
        }

        private int MethodIndex(Method method, string name)
        {
            return _native.TryGetMethod(method.Id, out var index)
                ? index
                : throw new ArgumentException("Method '" + method.Id + "' is not in the native domain.", name);
        }

        private int CompoundIndex(CompoundTask compound, string name)
        {
            return _native.TryGetCompound(compound.Id, out var index)
                ? index
                : throw new ArgumentException("Compound '" + compound.Id + "' is not in the native domain.", name);
        }

        // The C# outcome of a native one: compounds, methods and constraints of the C# domain, the remaining task
        // at the violation's position, and the native state written over the input.
        private PlanValidation ToManaged(NativePlanValidation validation, IReadOnlyList<PrimitiveTask> remainingTasks)
        {
            var violation = validation.Violation;
            if (violation == null)
            {
                return PlanValidation.Valid;
            }

            var conditions = new List<UnsatisfiedCondition>(violation.FailedConditions.Count);
            foreach (var entry in violation.FailedConditions)
            {
                var constraint = _constraints[entry.Constraint];
                conditions.Add(new UnsatisfiedCondition(constraint, entry.IsOpaque ? null : constraint.Conditions[entry.Condition], entry.Actual));
            }

            return new PlanValidation(new PlanViolation(
                violation.Kind,
                violation.PlanIndex,
                violation.StateBeforeViolation,
                violation.ReplanTarget < 0 ? null : _compounds[violation.ReplanTarget],
                violation.Method < 0 ? null : _methods[violation.Method],
                violation.Task < 0 ? null : remainingTasks[violation.PlanIndex],
                conditions,
                violation.FailedConditionKeys));
        }
    }
}
