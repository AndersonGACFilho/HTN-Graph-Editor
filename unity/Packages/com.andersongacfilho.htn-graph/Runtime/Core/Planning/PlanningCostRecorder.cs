namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>Sums the cost of the plans built by the planners it is attached to.</summary>
    public sealed class PlanningCostRecorder
    {
        private readonly List<PlanningStats> _stats = new List<PlanningStats>();
        private int _decisions;

        /// <summary>Subscribes to both cost events of <paramref name="planner"/>; disposing the result unsubscribes.</summary>
        /// <param name="planner">The planner.</param>
        /// <returns>A handle removing both subscriptions.</returns>
        /// <exception cref="ArgumentNullException">planner is null.</exception>
        public IDisposable Attach(Planner planner)
        {
            if (planner == null)
            {
                throw new ArgumentNullException(nameof(planner));
            }

            return new Attachment(planner.PlanBuilt.Subscribe(OnPlanBuilt), planner.PlanDecided.Subscribe(OnPlanDecided));
        }

        /// <summary>Records the cost of one call.</summary>
        /// <param name="stats">The stats of the call.</param>
        /// <exception cref="ArgumentNullException">stats is null.</exception>
        public void OnPlanBuilt(PlanningStats stats)
        {
            _stats.Add(stats ?? throw new ArgumentNullException(nameof(stats)));
        }

        /// <summary>Counts the decisions kept in one plan.</summary>
        /// <param name="decompositions">The records of the plan.</param>
        /// <exception cref="ArgumentNullException">decompositions is null.</exception>
        public void OnPlanDecided(IReadOnlyList<MethodDecomposition> decompositions)
        {
            if (decompositions == null)
            {
                throw new ArgumentNullException(nameof(decompositions));
            }

            _decisions += decompositions.Count(record => record.Candidates.Count > 1);
        }

        /// <summary>Forgets everything recorded.</summary>
        public void Reset()
        {
            _stats.Clear();
            _decisions = 0;
        }

        /// <summary>Returns the cost summed so far.</summary>
        /// <returns>The cost.</returns>
        public PlanningCost Snapshot()
        {
            return new PlanningCost(
                _stats.Count,
                TimeSpan.FromTicks(_stats.Sum(stats => stats.Duration.Ticks)),
                _stats.Sum(stats => stats.FeasibleMethodIds.Count),
                _stats.Sum(stats => stats.TriedMethodIds.Count),
                _stats.Sum(stats => stats.Backtracks),
                _stats.Count == 0 ? 0 : _stats.Max(stats => stats.MaxDepth),
                _decisions);
        }

        private sealed class Attachment : IDisposable
        {
            private IDisposable _built;
            private IDisposable _decided;

            public Attachment(IDisposable built, IDisposable decided)
            {
                _built = built;
                _decided = decided;
            }

            public void Dispose()
            {
                _built?.Dispose();
                _decided?.Dispose();
                _built = null;
                _decided = null;
            }
        }
    }
}
