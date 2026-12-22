namespace HtnGraph.Planning
{
    using System.Collections.Generic;
    using System.Diagnostics;
    using HtnGraph.Cost;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>
    /// Depth-first enumeration of the complete decompositions of a root sequence, keeping the cheapest
    /// under the agent's cost model and cutting branches that cannot beat it while pruning is safe.
    /// </summary>
    internal sealed class BranchAndBoundSearch
    {
        private readonly Planner _planner;
        private readonly OptimalSearchOptions _options;
        private readonly PrimitiveCostEstimator _costs;
        private readonly PreferenceWeights _weights;
        private readonly WorldState _state;
        private readonly List<string> _feasibleIds;
        private readonly List<string> _triedIds;
        private readonly List<PrimitiveTask> _tasks = new List<PrimitiveTask>();
        private readonly List<MethodDecomposition> _records = new List<MethodDecomposition>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private bool _pruningEnabled = true;
        private bool _stopped;
        private CostVector _cost;

        public BranchAndBoundSearch(Planner planner, WorldState state, List<string> feasibleIds, List<string> triedIds)
        {
            _planner = planner;
            _options = planner.Options.OptimalSearch;
            _costs = new PrimitiveCostEstimator(_options.CostModel.Objectives);
            _weights = _options.CostModel.CurrentWeights;
            _state = state;
            _feasibleIds = feasibleIds;
            _triedIds = triedIds;
            _cost = CostVector.Zero(_options.CostModel.Objectives.Count);
        }

        public List<PrimitiveTask> BestTasks { get; private set; }

        public List<MethodDecomposition> BestRecords { get; private set; }

        public CostVector BestCost { get; private set; }

        public bool Found => BestTasks != null;

        public bool BudgetExhausted { get; private set; }

        public bool PruningDisabled { get; private set; }

        public int Expansions { get; private set; }

        public int CompletePlansFound { get; private set; }

        public int Prunes { get; private set; }

        public int Backtracks { get; private set; }

        public int MaxDepth { get; private set; }

        public void Run(IReadOnlyList<ITask> roots)
        {
            Agenda agenda = null;
            for (var i = roots.Count - 1; i >= 0; i--)
            {
                agenda = new Agenda(roots[i], 0, null, agenda);
            }

            Search(agenda);
        }

        private void Search(Agenda agenda)
        {
            if (_stopped)
            {
                return;
            }

            if (agenda == null)
            {
                Complete();
                return;
            }

            if (agenda.Marker != null)
            {
                var marker = agenda.Marker;
                _records.Add(new MethodDecomposition(
                    marker.Method, marker.Compound, marker.StartIndex, _tasks.Count, marker.Depth, marker.Ordered, marker.Failed));
                Search(agenda.Next);
                _records.RemoveAt(_records.Count - 1);
                return;
            }

            switch (agenda.Task)
            {
                case PrimitiveTask primitive:
                    SearchPrimitive(primitive, agenda.Next);
                    break;
                case CompoundTask compound:
                    SearchCompound(compound, agenda.Depth, agenda.Next);
                    break;
                default:
                    throw new UnknownTaskTypeException(agenda.Task);
            }
        }

        private void SearchPrimitive(PrimitiveTask primitive, Agenda next)
        {
            if (!primitive.ArePreconditionsSatisfied(_state))
            {
                return;
            }

            using (_state.BeginTrial())
            {
                var step = _costs.ApplyAndMeasure(primitive, _state);
                var previous = _cost;
                _cost = _cost.Add(step);
                if (_pruningEnabled && !_options.CostModel.Scalarizer.IsPruningSafe(step, _weights))
                {
                    _pruningEnabled = false;
                    PruningDisabled = true;
                }

                if (_pruningEnabled && Found && _options.CostModel.Scalarizer.Compare(_cost, BestCost, _weights) >= 0)
                {
                    Prunes++;
                    _cost = previous;
                    return;
                }

                _tasks.Add(primitive);
                Search(next);
                _tasks.RemoveAt(_tasks.Count - 1);
                _cost = previous;
            }
        }

        private void SearchCompound(CompoundTask compound, int depth, Agenda next)
        {
            if (depth >= _planner.Options.MaxDepth)
            {
                return;
            }

            MaxDepth = System.Math.Max(MaxDepth, depth);
            var feasible = new List<Method>();
            compound.CollectFeasibleMethods(_state, feasible);
            foreach (var method in feasible)
            {
                _feasibleIds?.Add(method.Id);
            }

            var ordered = _planner.Strategy.OrderMethods(compound, feasible, depth, _state);
            _planner.RequirePermutation(compound, feasible, ordered);
            for (var k = 0; k < ordered.Count; k++)
            {
                if (OutOfBudget())
                {
                    BudgetExhausted = true;
                    _stopped = true;
                    return;
                }

                var method = ordered[k];
                Expansions++;
                _triedIds?.Add(method.Id);
                var completedBefore = CompletePlansFound;
                var failed = new Method[k];
                for (var i = 0; i < k; i++)
                {
                    failed[i] = ordered[i];
                }

                var marker = new Marker(method, compound, _tasks.Count, depth, ordered, failed);
                Agenda agenda = new Agenda(null, depth + 1, marker, next);
                for (var i = method.Subtasks.Count - 1; i >= 0; i--)
                {
                    agenda = new Agenda(method.Subtasks[i], depth + 1, null, agenda);
                }

                using (_state.BeginTrial())
                {
                    Search(agenda);
                }

                if (CompletePlansFound == completedBefore)
                {
                    Backtracks++;
                }

                if (_stopped)
                {
                    return;
                }
            }
        }

        private bool OutOfBudget()
        {
            return Expansions >= _options.MaxExpansions
                || (_options.TimeBudget.HasValue && _clock.Elapsed > _options.TimeBudget.Value);
        }

        private void Complete()
        {
            CompletePlansFound++;
            if (Found && _options.CostModel.Scalarizer.Compare(_cost, BestCost, _weights) >= 0)
            {
                return;
            }

            BestTasks = new List<PrimitiveTask>(_tasks);
            BestRecords = new List<MethodDecomposition>(_records);
            BestCost = _cost;
        }

        /// <summary>Immutable pending item: a task to plan, or the end of a method's subtasks.</summary>
        private sealed class Agenda
        {
            public Agenda(ITask task, int depth, Marker marker, Agenda next)
            {
                Task = task;
                Depth = depth;
                Marker = marker;
                Next = next;
            }

            public ITask Task { get; }

            public int Depth { get; }

            public Marker Marker { get; }

            public Agenda Next { get; }
        }

        /// <summary>Closes a method attempt: its record is built when the agenda reaches it.</summary>
        private sealed class Marker
        {
            public Marker(Method method, CompoundTask compound, int startIndex, int depth, IReadOnlyList<Method> ordered, IReadOnlyList<Method> failed)
            {
                Method = method;
                Compound = compound;
                StartIndex = startIndex;
                Depth = depth;
                Ordered = ordered;
                Failed = failed;
            }

            public Method Method { get; }

            public CompoundTask Compound { get; }

            public int StartIndex { get; }

            public int Depth { get; }

            public IReadOnlyList<Method> Ordered { get; }

            public IReadOnlyList<Method> Failed { get; }
        }
    }
}
