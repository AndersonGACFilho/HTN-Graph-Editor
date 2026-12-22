namespace HtnGraph.Planning
{
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>Outcome of one planning call.</summary>
    public sealed class PlanningResult
    {
        internal PlanningResult(
            List<PrimitiveTask> tasks,
            List<MethodDecomposition> decompositions,
            IReadOnlyWorldState finalState,
            List<ITask> plannedRoots,
            List<ITask> unplannedRoots)
        {
            Tasks = new ReadOnlyCollection<PrimitiveTask>(tasks.ToArray());
            Decompositions = new ReadOnlyCollection<MethodDecomposition>(decompositions.ToArray());
            FinalState = finalState;
            PlannedRoots = new ReadOnlyCollection<ITask>(plannedRoots.ToArray());
            UnplannedRoots = new ReadOnlyCollection<ITask>(unplannedRoots.ToArray());
        }

        /// <summary>Primitive tasks of the planned prefix, in execution order.</summary>
        public IReadOnlyList<PrimitiveTask> Tasks { get; }

        /// <summary>Report of the branch-and-bound search; null when the planner ran first-found search.</summary>
        public OptimalSearchReport OptimalSearch { get; internal set; }

        /// <summary>One record per method kept in the plan, children before their parent.</summary>
        public IReadOnlyList<MethodDecomposition> Decompositions { get; }

        /// <summary>Simulated state after the planned prefix.</summary>
        public IReadOnlyWorldState FinalState { get; }

        /// <summary>Root tasks that were planned, in order.</summary>
        public IReadOnlyList<ITask> PlannedRoots { get; }

        /// <summary>The first root that could not be planned and every root after it.</summary>
        public IReadOnlyList<ITask> UnplannedRoots { get; }

        /// <summary>True when the plan holds at least one primitive task.</summary>
        public bool HasPlan => Tasks.Count > 0;
    }
}
