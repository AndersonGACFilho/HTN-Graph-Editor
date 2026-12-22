namespace HtnGraph.Cost
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>Replays a plan's effects from an initial state to predict its cost.</summary>
    public sealed class PlanCostCalculator
    {
        private readonly PrimitiveCostEstimator _estimator;

        /// <summary>Creates a calculator.</summary>
        /// <param name="objectives">The objectives defining the vector layout.</param>
        /// <exception cref="ArgumentNullException">objectives is null.</exception>
        public PlanCostCalculator(ObjectiveSet objectives)
        {
            _estimator = new PrimitiveCostEstimator(objectives ?? throw new ArgumentNullException(nameof(objectives)));
        }

        /// <summary>Predicts the cost of the tasks applied in order from the initial state, which is never modified.</summary>
        /// <param name="tasks">The plan's tasks.</param>
        /// <param name="initialState">The state the plan starts from.</param>
        /// <returns>The cost per task, per slice and in total.</returns>
        /// <exception cref="ArgumentNullException">An argument or a task is null.</exception>
        public PlanCost Calculate(IReadOnlyList<PrimitiveTask> tasks, IReadOnlyWorldState initialState)
        {
            if (tasks == null)
            {
                throw new ArgumentNullException(nameof(tasks));
            }

            if (initialState == null)
            {
                throw new ArgumentNullException(nameof(initialState));
            }

            var state = initialState.Copy();
            var perTask = new CostVector[tasks.Count];
            for (var i = 0; i < perTask.Length; i++)
            {
                perTask[i] = _estimator.ApplyAndMeasure(tasks[i] ?? throw new ArgumentNullException(nameof(tasks), "A task is null"), state);
            }

            return new PlanCost(perTask, _estimator.Objectives.Count);
        }

        /// <summary>Predicts the cost of a planning result from the state it was planned from (not its final state).</summary>
        /// <param name="result">The planning result.</param>
        /// <param name="initialState">The state the plan was planned from.</param>
        /// <returns>The cost per task, per slice and in total.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public PlanCost Calculate(PlanningResult result, IReadOnlyWorldState initialState)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            return Calculate(result.Tasks, initialState);
        }
    }
}
