namespace HtnGraph.Cost
{
    using System;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>
    /// Predicts the cost of a Primitive from the change its effects cause on a simulated state.
    /// Reuses one snapshot buffer, so an instance is not thread-safe: use one per agent or planner.
    /// </summary>
    public sealed class PrimitiveCostEstimator
    {
        private readonly ObjectiveSnapshot _before;

        /// <summary>Creates an estimator.</summary>
        /// <param name="objectives">The objectives defining the vector layout.</param>
        /// <exception cref="ArgumentNullException">objectives is null.</exception>
        public PrimitiveCostEstimator(ObjectiveSet objectives)
        {
            Objectives = objectives ?? throw new ArgumentNullException(nameof(objectives));
            _before = new ObjectiveSnapshot(objectives.Keys);
        }

        /// <summary>The objectives defining the vector layout.</summary>
        public ObjectiveSet Objectives { get; }

        /// <summary>Returns the cost of applying the task's effects to the state, leaving the state unchanged.</summary>
        /// <param name="task">The primitive; its preconditions are not checked.</param>
        /// <param name="state">The simulated state; rolled back even when an effect throws.</param>
        /// <returns>The cost.</returns>
        public CostVector Estimate(PrimitiveTask task, WorldState state)
        {
            Require(task, state);
            using (state.BeginTrial())
            {
                return Measure(task, state);
            }
        }

        /// <summary>Applies the task's effects to the state and returns the cost of that change.</summary>
        /// <param name="task">The primitive; its preconditions are not checked.</param>
        /// <param name="state">The simulated state; the effects stay applied.</param>
        /// <returns>The cost.</returns>
        public CostVector ApplyAndMeasure(PrimitiveTask task, WorldState state)
        {
            Require(task, state);
            return Measure(task, state);
        }

        private static void Require(PrimitiveTask task, WorldState state)
        {
            if (task == null)
            {
                throw new ArgumentNullException(nameof(task));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }
        }

        private CostVector Measure(PrimitiveTask task, WorldState state)
        {
            _before.Capture(state);
            task.ApplyPlanningEffects(state);
            return Objectives.Measure(_before, state);
        }
    }
}
