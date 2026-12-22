namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Cost;
    using HtnGraph.Domain;
    using HtnGraph.Events;
    using HtnGraph.World;

    /// <summary>Builds plans by recursive HTN decomposition with method-level backtracking.</summary>
    public sealed class Planner
    {
        private bool _isPlanning;
        private WorldState _simulated;
        private List<PrimitiveTask> _tasks;
        private List<MethodDecomposition> _records;
        private bool _traceOn;
        private List<string> _feasibleIds;
        private List<string> _triedIds;
        private int _backtracks;
        private int _maxDepth;
        private CompoundTask _excludeTask;
        private IReadOnlyCollection<string> _excludedTop;

        /// <summary>Creates a planner over a shared, read-only domain.</summary>
        /// <param name="domain">The domain.</param>
        /// <param name="strategy">The method selection strategy.</param>
        /// <param name="options">Limits, or null for the defaults.</param>
        /// <exception cref="ArgumentNullException"><paramref name="domain"/> or <paramref name="strategy"/> is null.</exception>
        public Planner(Domain domain, IMethodSelectionStrategy strategy, PlannerOptions options = null)
        {
            Domain = domain ?? throw new ArgumentNullException(nameof(domain));
            Strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
            Options = options ?? new PlannerOptions();
        }

        /// <summary>Domain whose tasks the planner decomposes.</summary>
        public Domain Domain { get; }

        /// <summary>Strategy that orders feasible methods.</summary>
        public IMethodSelectionStrategy Strategy { get; }

        /// <summary>Limits applied to every call.</summary>
        public PlannerOptions Options { get; }

        /// <summary>Whether an agent owns this planner; set once by HtnAgent.</summary>
        internal bool IsOwned { get; set; }

        /// <summary>ID of the owning agent, when owned.</summary>
        internal string OwnerAgentId { get; set; }

        /// <summary>Raised once per Plan call with the cost of that call.</summary>
        public HtnEvent<PlanningStats> PlanBuilt { get; } = new HtnEvent<PlanningStats>();

        /// <summary>Raised once per Plan call, after PlanBuilt, with the records of the returned plan.</summary>
        public HtnEvent<IReadOnlyList<MethodDecomposition>> PlanDecided { get; } = new HtnEvent<IReadOnlyList<MethodDecomposition>>();

        /// <summary>Raised synchronously for each step of the search while a Plan call runs.</summary>
        public HtnEvent<PlanningTraceEntry> TraceRecorded { get; } = new HtnEvent<PlanningTraceEntry>();

        /// <summary>Plans the root tasks in order from a private copy of <paramref name="state"/>.</summary>
        /// <param name="rootTasks">Root tasks, compound or primitive, planned in order.</param>
        /// <param name="state">State the plan starts from; never written.</param>
        /// <returns>The planned prefix, its decomposition records and the roots left out.</returns>
        /// <exception cref="ArgumentNullException">rootTasks, an element of it, or state is null.</exception>
        /// <exception cref="InvalidOperationException">Plan is called again while planning.</exception>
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

            if (rootTasks.Any(root => root == null))
            {
                throw new ArgumentNullException(nameof(rootTasks), "A root task is null");
            }

            return Run(rootTasks, state, true);
        }

        /// <summary>Decomposes one Compound from a state, with some of its Methods excluded at the top level.</summary>
        /// <param name="task">The compound to decompose.</param>
        /// <param name="state">State the decomposition starts from; never written.</param>
        /// <param name="excludedMethodIds">Method ids removed from the top-level feasible list (not from nested occurrences); null for none.</param>
        /// <returns>The sub-plan with records relative to position 0 and depth 0; the compound is unplanned when no decomposition exists.</returns>
        /// <exception cref="ArgumentNullException">task or state is null.</exception>
        /// <exception cref="InvalidOperationException">Called while planning.</exception>
        public PlanningResult Decompose(CompoundTask task, IReadOnlyWorldState state, IReadOnlyCollection<string> excludedMethodIds)
        {
            if (task == null)
            {
                throw new ArgumentNullException(nameof(task));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (_isPlanning)
            {
                throw new InvalidOperationException("Planner.Plan is not reentrant.");
            }

            _excludeTask = task;
            _excludedTop = excludedMethodIds ?? Array.Empty<string>();
            try
            {
                return Run(new ITask[] { task }, state, false);
            }
            finally
            {
                _excludeTask = null;
                _excludedTop = null;
            }
        }

        /// <summary>Raises PlanDecided with records decided outside Plan (a partial replan's inserted records).</summary>
        internal void AnnounceDecision(IReadOnlyList<MethodDecomposition> records)
        {
            if (PlanDecided.HasSubscribers)
            {
                PlanDecided.Invoke(records);
            }
        }

        private PlanningResult Run(IReadOnlyList<ITask> rootTasks, IReadOnlyWorldState state, bool announce)
        {
            if (_isPlanning)
            {
                throw new InvalidOperationException("Planner.Plan is not reentrant.");
            }

            _isPlanning = true;
            try
            {
                var startTimestamp = Stopwatch.GetTimestamp();
                var statsOn = PlanBuilt.HasSubscribers;
                var decidedOn = announce && PlanDecided.HasSubscribers;
                _traceOn = TraceRecorded.HasSubscribers;
                _feasibleIds = statsOn ? new List<string>() : null;
                _triedIds = statsOn ? new List<string>() : null;
                _backtracks = 0;
                _maxDepth = 0;
                _simulated = state.Copy();
                var result = Options.OptimalSearch == null || !announce ? PlanFirstFound(rootTasks) : PlanOptimal(rootTasks, state);
                if (statsOn)
                {
                    var elapsed = Stopwatch.GetTimestamp() - startTimestamp;
                    var duration = TimeSpan.FromTicks((long)(elapsed * ((double)TimeSpan.TicksPerSecond / Stopwatch.Frequency)));
                    PlanBuilt.Invoke(new PlanningStats(duration, _feasibleIds, _triedIds, _backtracks, _maxDepth));
                }

                if (decidedOn)
                {
                    PlanDecided.Invoke(result.Decompositions);
                }

                return result;
            }
            finally
            {
                _simulated = null;
                _tasks = null;
                _records = null;
                _feasibleIds = null;
                _triedIds = null;
                _isPlanning = false;
            }
        }

        /// <summary>Checks that a strategy returned a permutation of the feasible methods; shared with the optimal search.</summary>
        internal void RequirePermutation(CompoundTask task, IReadOnlyList<Method> feasible, IReadOnlyList<Method> ordered)
        {
            RequirePermutation(task, feasible.ToList(), ordered);
        }

        private PlanningResult PlanFirstFound(IReadOnlyList<ITask> rootTasks)
        {
            _tasks = new List<PrimitiveTask>();
            _records = new List<MethodDecomposition>();
            var planned = new List<ITask>();
            var unplanned = new List<ITask>();
            for (var i = 0; i < rootTasks.Count; i++)
            {
                if (_traceOn)
                {
                    TraceRecorded.Invoke(PlanningTraceEntry.RootStarted(rootTasks[i]));
                }

                if (!PlanTask(rootTasks[i], 0))
                {
                    if (_traceOn)
                    {
                        TraceRecorded.Invoke(PlanningTraceEntry.RootUnplanned(rootTasks[i]));
                    }

                    unplanned.AddRange(rootTasks.Skip(i));
                    break;
                }

                planned.Add(rootTasks[i]);
            }

            return new PlanningResult(_tasks, _records, _simulated, planned, unplanned);
        }

        private PlanningResult PlanOptimal(IReadOnlyList<ITask> rootTasks, IReadOnlyWorldState state)
        {
            var search = new BranchAndBoundSearch(this, _simulated, _feasibleIds, _triedIds);
            search.Run(rootTasks);
            _backtracks += search.Backtracks;
            _maxDepth = Math.Max(_maxDepth, search.MaxDepth);
            PlanningResult result;
            CostVector cost;
            if (search.Found)
            {
                var final = state.Copy();
                foreach (var task in search.BestTasks)
                {
                    task.ApplyPlanningEffects(final);
                }

                result = new PlanningResult(search.BestTasks, search.BestRecords, final, rootTasks.ToList(), new List<ITask>());
                cost = search.BestCost;
            }
            else
            {
                result = PlanFirstFound(rootTasks);
                cost = new PlanCostCalculator(Options.OptimalSearch.CostModel.Objectives).Calculate(result.Tasks, state).Total;
            }

            result.OptimalSearch = new OptimalSearchReport(
                cost, search.Found, search.BudgetExhausted, search.PruningDisabled, search.Expansions, search.CompletePlansFound, search.Prunes);
            return result;
        }

        private bool PlanTask(ITask task, int depth)
        {
            switch (task)
            {
                case PrimitiveTask primitive:
                    return PlanPrimitive(primitive, depth);
                case CompoundTask compound:
                    return PlanCompound(compound, depth);
                default:
                    throw new UnknownTaskTypeException(task);
            }
        }

        private bool PlanPrimitive(PrimitiveTask primitive, int depth)
        {
            if (!primitive.ArePreconditionsSatisfied(_simulated))
            {
                if (_traceOn)
                {
                    TraceRecorded.Invoke(PlanningTraceEntry.PrimitiveRejected(
                        primitive, depth, ConstraintEvaluation.FindUnsatisfied(primitive.Preconditions, _simulated)));
                }

                return false;
            }

            primitive.ApplyPlanningEffects(_simulated);
            _tasks.Add(primitive);
            var index = _tasks.Count - 1;
            if (_traceOn)
            {
                TraceRecorded.Invoke(PlanningTraceEntry.PrimitivePlanned(primitive, depth, index));
            }

            return true;
        }

        private bool PlanCompound(CompoundTask task, int depth)
        {
            if (depth >= Options.MaxDepth)
            {
                if (_traceOn)
                {
                    TraceRecorded.Invoke(PlanningTraceEntry.DepthLimitReached(task, depth));
                }

                return false;
            }

            _maxDepth = Math.Max(_maxDepth, depth);
            var feasible = new List<Method>();
            task.CollectFeasibleMethods(_simulated, feasible);
            if (depth == 0 && _excludedTop != null && ReferenceEquals(task, _excludeTask))
            {
                feasible.RemoveAll(method => _excludedTop.Contains(method.Id));
            }

            _feasibleIds?.AddRange(feasible.Select(method => method.Id));
            var ordered = Strategy.OrderMethods(task, feasible, depth, _simulated);
            RequirePermutation(task, feasible, ordered);
            if (_traceOn)
            {
                TraceRecorded.Invoke(PlanningTraceEntry.CompoundExpanded(task, depth, feasible, ordered, Infeasible(task, feasible)));
            }
            for (var k = 0; k < ordered.Count; k++)
            {
                var method = ordered[k];
                var startIndex = _tasks.Count;
                var recordCount = _records.Count;
                _triedIds?.Add(method.Id);
                using (var trial = _simulated.BeginTrial())
                {
                    if (PlanSubtasks(method, depth + 1))
                    {
                        trial.Commit();
                        _records.Add(new MethodDecomposition(
                            method, task, startIndex, _tasks.Count, depth, ordered, Prefix(ordered, k)));
                        var endIndex = _tasks.Count;
                        if (_traceOn)
                        {
                            TraceRecorded.Invoke(PlanningTraceEntry.MethodApplied(task, depth, method, startIndex, endIndex));
                        }

                        return true;
                    }
                }

                _tasks.RemoveRange(startIndex, _tasks.Count - startIndex);
                _records.RemoveRange(recordCount, _records.Count - recordCount);
                _backtracks++;
                if (_traceOn)
                {
                    TraceRecorded.Invoke(PlanningTraceEntry.MethodFailed(task, depth, method));
                }
            }

            return false;
        }

        private bool PlanSubtasks(Method method, int depth)
        {
            foreach (var subtask in method.Subtasks)
            {
                if (!PlanTask(subtask, depth))
                {
                    return false;
                }
            }

            return true;
        }

        private List<InfeasibleMethod> Infeasible(CompoundTask task, List<Method> feasible)
        {
            var infeasible = new List<InfeasibleMethod>();
            foreach (var method in task.Methods)
            {
                if (feasible.Contains(method))
                {
                    continue;
                }

                var failed = ConstraintEvaluation.FindUnsatisfied(method.Preconditions, _simulated)
                    .Concat(ConstraintEvaluation.FindUnsatisfied(method.Invariants, _simulated))
                    .ToList();
                infeasible.Add(new InfeasibleMethod(method, failed));
            }

            return infeasible;
        }

        private static IReadOnlyList<Method> Prefix(IReadOnlyList<Method> ordered, int count)
        {
            var prefix = new Method[count];
            for (var i = 0; i < count; i++)
            {
                prefix[i] = ordered[i];
            }

            return prefix;
        }

        private void RequirePermutation(CompoundTask task, List<Method> feasible, IReadOnlyList<Method> ordered)
        {
            var valid = ordered != null && ordered.Count == feasible.Count;
            if (valid)
            {
                var remaining = new HashSet<Method>(feasible);
                foreach (var method in ordered)
                {
                    if (method == null || !remaining.Remove(method))
                    {
                        valid = false;
                        break;
                    }
                }
            }

            if (!valid)
            {
                var returned = ordered == null ? "null" : string.Join(", ", ordered.Select(m => m?.Id ?? "null"));
                throw new MethodOrderingException("Strategy " + Strategy.GetType().Name + " returned an invalid order for task '"
                    + task.Id + "': expected a permutation of [" + string.Join(", ", feasible.Select(m => m.Id))
                    + "], got [" + returned + "].");
            }
        }
    }
}
