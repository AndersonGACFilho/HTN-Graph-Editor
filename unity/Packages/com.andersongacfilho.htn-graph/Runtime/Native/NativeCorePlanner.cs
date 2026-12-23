namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.ExceptionServices;
    using System.Runtime.InteropServices;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Events;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>
    /// The C# core's <see cref="Planner"/> API with the search in the native core (#65, the swap point of
    /// ADR 0002): <see cref="Plan"/> returns a <see cref="PlanningResult"/> of the C# domain's tasks and
    /// methods, and <see cref="PlanBuilt"/>, <see cref="PlanDecided"/> and <see cref="TraceRecorded"/> carry
    /// the C# core's payloads. The C# domain is mirrored into a <see cref="NativeDomain"/> (data constraints
    /// and effect sets only), roots and states are matched by ID and key, and the strategy runs natively:
    /// <see cref="DepthFirstStrategy"/> as the native depth-first strategy, any other C# strategy through a
    /// <see cref="NativeStrategyBridge"/>. A native event is subscribed only while its C# event has
    /// subscribers, checked at the start of each call as the C# planner reads them. Single owner, not
    /// reentrant; dispose it to release the native planner.
    /// </summary>
    public sealed class NativeCorePlanner : IDisposable
    {
        private readonly NativeDomain _native;
        private readonly bool _ownsDomain;
        private readonly NativeStrategy _nativeStrategy;
        private readonly NativePlanner _planner;
        private readonly Bridge _bridge;
        private readonly CompoundTask[] _compounds;
        private readonly PrimitiveTask[] _primitives;
        private readonly Method[] _methods;
        private readonly Constraint[] _constraints;
        private readonly string[] _keys;
        private readonly List<NativeTaskRef> _roots = new List<NativeTaskRef>();
        private IReadOnlyList<ITask> _rootTasks;
        private int _rootPosition;
        private bool _planning;
        private bool _disposed;

        /// <summary>Creates a planner over a C# core domain, mirrored into a native domain the planner owns.</summary>
        /// <param name="domain">The domain.</param>
        /// <param name="strategy">The method selection strategy.</param>
        /// <param name="options">Limits, or null for the defaults.</param>
        /// <exception cref="ArgumentNullException">domain or strategy is null.</exception>
        /// <exception cref="NotSupportedException">The domain holds C# free logic, or the options ask for the branch-and-bound search (#73).</exception>
        public NativeCorePlanner(HtnGraph.Domain.Domain domain, IMethodSelectionStrategy strategy, PlannerOptions options = null)
            : this(domain, null, strategy, options)
        {
        }

        /// <summary>Creates a planner over a C# core domain and its native counterpart, which it does not own.</summary>
        /// <param name="domain">The domain.</param>
        /// <param name="nativeDomain">The native domain with the same IDs (for example from <see cref="NativeDomainBuilder.BuildFrom"/>), or null to mirror <paramref name="domain"/>.</param>
        /// <param name="strategy">The method selection strategy.</param>
        /// <param name="options">Limits, or null for the defaults.</param>
        /// <exception cref="ArgumentNullException">domain or strategy is null.</exception>
        /// <exception cref="NotSupportedException">The domain holds C# free logic, or the options ask for the branch-and-bound search (#73).</exception>
        public NativeCorePlanner(HtnGraph.Domain.Domain domain, NativeDomain nativeDomain, IMethodSelectionStrategy strategy, PlannerOptions options = null)
        {
            Domain = domain ?? throw new ArgumentNullException(nameof(domain));
            Strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
            Options = options ?? new PlannerOptions();
            if (Options.OptimalSearch != null)
            {
                throw new NotSupportedException("The native planner has no branch-and-bound search yet (#73).");
            }

            _ownsDomain = nativeDomain == null;
            _native = nativeDomain ?? NativeDomainBuilder.BuildFrom(domain);
            try
            {
                _nativeStrategy = strategy is DepthFirstStrategy ? new NativeDepthFirstStrategy() : new NativeStrategyBridge(strategy, domain);
                _planner = new NativePlanner(_native, _nativeStrategy, Options.MaxDepth);
                _compounds = Lookup(_native.CompoundCount, _native.CompoundId, id => domain.TryGetCompound(id, out var task) ? task : null);
                _primitives = Lookup(_native.PrimitiveCount, _native.PrimitiveId, id => domain.TryGetPrimitive(id, out var task) ? task : null);
                _methods = Lookup(_native.MethodCount, _native.MethodId, id => domain.TryGetMethod(id, out var method) ? method : null);
                var byName = ConstraintsByName(domain);
                _constraints = Lookup(_native.ConstraintCount, id => _native.ConstraintAt(id).Name, name => byName.TryGetValue(name, out var constraint) ? constraint : null);
                _keys = Lookup(_native.KeyCount, _native.KeyName, name => name);
                _bridge = new Bridge(this);
            }
            catch
            {
                Release();
                throw;
            }
        }

        /// <summary>Domain whose tasks the planner decomposes.</summary>
        public HtnGraph.Domain.Domain Domain { get; }

        /// <summary>Strategy that orders feasible methods.</summary>
        public IMethodSelectionStrategy Strategy { get; }

        /// <summary>Limits applied to every call.</summary>
        public PlannerOptions Options { get; }

        /// <summary>The native counterpart of <see cref="Domain"/>.</summary>
        public NativeDomain NativeDomain => _native;

        /// <summary>The native planner; for a native cost recorder.</summary>
        public NativePlanner NativePlanner => _planner;

        /// <summary>Raised once per Plan call with the cost of that call.</summary>
        public HtnEvent<PlanningStats> PlanBuilt { get; } = new HtnEvent<PlanningStats>();

        /// <summary>Raised once per Plan call, after PlanBuilt, with the records of the returned plan.</summary>
        public HtnEvent<IReadOnlyList<MethodDecomposition>> PlanDecided { get; } = new HtnEvent<IReadOnlyList<MethodDecomposition>>();

        /// <summary>Raised synchronously for each step of the search while a Plan call runs.</summary>
        public HtnEvent<PlanningTraceEntry> TraceRecorded { get; } = new HtnEvent<PlanningTraceEntry>();

        /// <summary>Plans the root tasks in order from a private copy of <paramref name="state"/>, as <see cref="Planner.Plan"/> does.</summary>
        /// <param name="rootTasks">Root tasks, compound or primitive, planned in order; matched by ID with the native domain.</param>
        /// <param name="state">State the plan starts from; never written.</param>
        /// <returns>The planned prefix, its decomposition records and the roots left out.</returns>
        /// <exception cref="ArgumentNullException">rootTasks, an element of it, or state is null.</exception>
        /// <exception cref="ArgumentException">A primitive or compound root is not in the domain.</exception>
        /// <exception cref="InvalidOperationException">Plan is called again while planning.</exception>
        /// <exception cref="UnknownTaskTypeException">A root is neither a primitive nor a compound.</exception>
        /// <exception cref="MethodOrderingException">The strategy returned something other than a permutation.</exception>
        /// <remarks>Exceptions of conditions, effects, the strategy and event handlers propagate as from the C# planner.</remarks>
        public PlanningResult Plan(IReadOnlyList<ITask> rootTasks, IReadOnlyWorldState state)
        {
            if (rootTasks == null)
            {
                throw new ArgumentNullException(nameof(rootTasks));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            for (var i = 0; i < rootTasks.Count; i++)
            {
                if (rootTasks[i] == null)
                {
                    throw new ArgumentNullException(nameof(rootTasks), "A root task is null");
                }
            }

            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(NativeCorePlanner));
            }

            if (_planning)
            {
                throw new InvalidOperationException(NativeErrors.ReentrantMessage);
            }

            _planning = true;
            try
            {
                // Subscriber presence is read once, at the start of the call, as the C# planner reads it.
                var decidedOn = PlanDecided.HasSubscribers;
                _bridge.Sync(PlannerEventBridge.PlanBuilt, PlanBuilt.HasSubscribers);
                _bridge.Sync(PlannerEventBridge.TraceRecorded, TraceRecorded.HasSubscribers);
                ToNativeRoots(rootTasks);
                _rootTasks = rootTasks;
                _rootPosition = -1;
                int status;
                Exception failure;
                using (var native = ToNativeState(state))
                {
                    status = _planner.PlanCore(native, _roots, out failure, state);
                }

                if (status == (int)HtnNativeStatus.UnknownTaskType)
                {
                    throw new UnknownTaskTypeException(rootTasks[_planner.PlannedRoots]);
                }

                if (failure != null)
                {
                    ExceptionDispatchInfo.Capture(failure).Throw();
                }

                var result = Result(rootTasks, state);
                if (decidedOn)
                {
                    PlanDecided.Invoke(result.Decompositions);
                }

                return result;
            }
            finally
            {
                _rootTasks = null;
                _planning = false;
            }
        }

        /// <summary>Destroys the native planner and strategy, and the native domain when the planner made it.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Release();
        }

        private static T[] Lookup<T>(int count, Func<int, string> name, Func<string, T> find)
        {
            var items = new T[count];
            for (var i = 0; i < count; i++)
            {
                items[i] = find(name(i));
            }

            return items;
        }

        private static Dictionary<string, Constraint> ConstraintsByName(HtnGraph.Domain.Domain domain)
        {
            var byName = new Dictionary<string, Constraint>(StringComparer.Ordinal);
            foreach (var constraint in domain.Constraints.Constraints)
            {
                byName[constraint.Name] = constraint;
            }

            foreach (var method in domain.Methods)
            {
                Add(byName, method.Preconditions);
                Add(byName, method.Invariants);
            }

            foreach (var primitive in domain.Primitives)
            {
                Add(byName, primitive.Preconditions);
            }

            return byName;
        }

        private static void Add(Dictionary<string, Constraint> byName, IReadOnlyList<Constraint> constraints)
        {
            foreach (var constraint in constraints)
            {
                if (!byName.ContainsKey(constraint.Name))
                {
                    byName.Add(constraint.Name, constraint);
                }
            }
        }

        private static int[] Indices(IntPtr items, int count)
        {
            var indices = new int[count];
            if (count > 0)
            {
                Marshal.Copy(items, indices, 0, count);
            }

            return indices;
        }

        private void Release()
        {
            _bridge?.Dispose();
            _planner?.Dispose();
            _nativeStrategy?.Dispose();
            if (_ownsDomain)
            {
                _native?.Dispose();
            }
        }

        private void ToNativeRoots(IReadOnlyList<ITask> rootTasks)
        {
            _roots.Clear();
            foreach (var root in rootTasks)
            {
                switch (root)
                {
                    case PrimitiveTask primitive:
                        _roots.Add(_native.TryGetPrimitive(primitive.Id, out var p)
                            ? NativeTaskRef.Primitive(p)
                            : throw new ArgumentException("Primitive '" + primitive.Id + "' is not in the native domain.", nameof(rootTasks)));
                        break;
                    case CompoundTask compound:
                        _roots.Add(_native.TryGetCompound(compound.Id, out var c)
                            ? NativeTaskRef.Compound(c)
                            : throw new ArgumentException("Compound '" + compound.Id + "' is not in the native domain.", nameof(rootTasks)));
                        break;
                    default:
                        // Index -1: the native planner fails with UnknownTaskType when it reaches this root.
                        _roots.Add(NativeTaskRef.Primitive(-1));
                        break;
                }
            }
        }

        private NativeWorldState ToNativeState(IReadOnlyWorldState state)
        {
            var native = new NativeWorldState(_native);
            try
            {
                foreach (var entry in state.GetEntries())
                {
                    // A key no condition or effect of the domain names cannot change the plan.
                    if (_native.TryGetKey(entry.Key, out var key))
                    {
                        native.Set(key, entry.Value);
                    }
                }
            }
            catch
            {
                native.Dispose();
                throw;
            }

            return native;
        }

        private PlanningResult Result(IReadOnlyList<ITask> rootTasks, IReadOnlyWorldState state)
        {
            var tasks = new List<PrimitiveTask>(_planner.Tasks.Count);
            foreach (var task in _planner.Tasks)
            {
                tasks.Add(_primitives[task]);
            }

            var records = new List<MethodDecomposition>(_planner.Records.Count);
            foreach (var record in _planner.Records)
            {
                var candidates = Methods(record.Candidates);
                var failed = new Method[record.FailedCount];
                Array.Copy(candidates, failed, failed.Length);
                records.Add(new MethodDecomposition(
                    _methods[record.Method], _compounds[record.Compound], record.Start, record.End, record.Depth, candidates, failed));
            }

            var planned = new List<ITask>();
            var unplanned = new List<ITask>();
            for (var i = 0; i < rootTasks.Count; i++)
            {
                (i < _planner.PlannedRoots ? planned : unplanned).Add(rootTasks[i]);
            }

            return new PlanningResult(tasks, records, FinalState(state), planned, unplanned);
        }

        // The input's copy with the simulated values written over it: keys the domain does not know keep
        // their input values, as in the C# planner's copy.
        private WorldState FinalState(IReadOnlyWorldState state)
        {
            var final = state.Copy();
            var simulated = HtnNative.PlannerState(_planner.Handle);
            for (var key = 0; key < _keys.Length; key++)
            {
                if (HtnNative.StateGet(simulated, key, out var raw) != 1)
                {
                    continue;
                }

                var value = NativeValues.FromNative(raw, simulated);
                if (!final.TryGetValue(_keys[key], out var current) || !current.Equals(value))
                {
                    final.Set(_keys[key], value);
                }
            }

            return final;
        }

        private Method[] Methods(IReadOnlyList<int> indices)
        {
            var methods = new Method[indices.Count];
            for (var i = 0; i < methods.Length; i++)
            {
                methods[i] = _methods[indices[i]];
            }

            return methods;
        }

        private List<UnsatisfiedCondition> Conditions(IntPtr entries, int start, int count, IntPtr state)
        {
            var size = Marshal.SizeOf<HtnNativeUnsatisfied>();
            var conditions = new List<UnsatisfiedCondition>(count);
            for (var i = start; i < start + count; i++)
            {
                var entry = Marshal.PtrToStructure<HtnNativeUnsatisfied>(entries + (i * size));
                var constraint = _constraints[entry.Constraint];
                var condition = entry.Condition < 0 ? null : constraint.Conditions[entry.Condition];
                WorldValue? actual = entry.HasActual != 0 ? NativeValues.FromNative(entry.Actual, state) : (WorldValue?)null;
                conditions.Add(new UnsatisfiedCondition(constraint, condition, actual));
            }

            return conditions;
        }

        private PlanningStats Stats(IntPtr payload)
        {
            var stats = Marshal.PtrToStructure<HtnNativePlanningStats>(payload);
            return new PlanningStats(
                TimeSpan.FromTicks(stats.DurationTicks),
                Ids(Indices(stats.FeasibleMethods, stats.FeasibleCount)),
                Ids(Indices(stats.TriedMethods, stats.TriedCount)),
                stats.Backtracks,
                stats.MaxDepth);
        }

        private string[] Ids(int[] methods)
        {
            var ids = new string[methods.Length];
            for (var i = 0; i < ids.Length; i++)
            {
                ids[i] = _methods[methods[i]].Id;
            }

            return ids;
        }

        private PlanningTraceEntry Entry(IntPtr payload)
        {
            var entry = Marshal.PtrToStructure<HtnNativeTraceEntry>(payload);
            switch ((PlanningTraceKind)entry.Kind)
            {
                case PlanningTraceKind.RootStarted:
                    _rootPosition++;
                    return PlanningTraceEntry.RootStarted(_rootTasks[_rootPosition]);
                case PlanningTraceKind.RootUnplanned:
                    return PlanningTraceEntry.RootUnplanned(_rootTasks[_rootPosition]);
                case PlanningTraceKind.CompoundExpanded:
                    return Expanded(entry);
                case PlanningTraceKind.MethodApplied:
                    return PlanningTraceEntry.MethodApplied(_compounds[entry.Task.Index], entry.Depth, _methods[entry.Method], entry.Start, entry.End);
                case PlanningTraceKind.MethodFailed:
                    return PlanningTraceEntry.MethodFailed(_compounds[entry.Task.Index], entry.Depth, _methods[entry.Method]);
                case PlanningTraceKind.PrimitivePlanned:
                    return PlanningTraceEntry.PrimitivePlanned(_primitives[entry.Task.Index], entry.Depth, entry.Start);
                case PlanningTraceKind.PrimitiveRejected:
                    return PlanningTraceEntry.PrimitiveRejected(
                        _primitives[entry.Task.Index], entry.Depth, Conditions(entry.Conditions, 0, entry.ConditionCount, entry.State));
                default:
                    return PlanningTraceEntry.DepthLimitReached(_compounds[entry.Task.Index], entry.Depth);
            }
        }

        private PlanningTraceEntry Expanded(HtnNativeTraceEntry entry)
        {
            var size = Marshal.SizeOf<HtnNativeInfeasible>();
            var infeasible = new List<InfeasibleMethod>(entry.InfeasibleCount);
            for (var i = 0; i < entry.InfeasibleCount; i++)
            {
                var method = Marshal.PtrToStructure<HtnNativeInfeasible>(entry.Infeasible + (i * size));
                infeasible.Add(new InfeasibleMethod(
                    _methods[method.Method], Conditions(entry.Conditions, method.ConditionStart, method.ConditionCount, entry.State)));
            }

            return PlanningTraceEntry.CompoundExpanded(
                _compounds[entry.Task.Index],
                entry.Depth,
                Methods(Indices(entry.Feasible, entry.FeasibleCount)),
                Methods(Indices(entry.Offered, entry.OfferedCount)),
                infeasible);
        }

        /// <summary>Raises the C# events from native payloads.</summary>
        private sealed class Bridge : PlannerEventBridge
        {
            private readonly NativeCorePlanner _owner;

            public Bridge(NativeCorePlanner owner)
                : base(owner._planner.Handle)
            {
                _owner = owner;
            }

            public override void Raise(int kind, IntPtr payload)
            {
                if (kind == PlanBuilt)
                {
                    _owner.PlanBuilt.Invoke(_owner.Stats(payload));
                }
                else if (kind == TraceRecorded)
                {
                    _owner.TraceRecorded.Invoke(_owner.Entry(payload));
                }
            }
        }
    }
}
