namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Cost;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>Estimates a Method's cost by simulating its subtasks on a scratch copy of the state; not thread-safe.</summary>
    public sealed class MethodCostEstimator
    {
        private readonly PrimitiveCostEstimator _primitiveCosts;
        private readonly CostLookaheadOptions _options;
        private int _expansions;

        /// <summary>Creates an estimator.</summary>
        /// <param name="primitiveCosts">Measures each simulated primitive.</param>
        /// <param name="options">Lookahead limits, or null for the defaults.</param>
        /// <exception cref="ArgumentNullException">primitiveCosts is null.</exception>
        public MethodCostEstimator(PrimitiveCostEstimator primitiveCosts, CostLookaheadOptions options)
        {
            _primitiveCosts = primitiveCosts ?? throw new ArgumentNullException(nameof(primitiveCosts));
            _options = options ?? new CostLookaheadOptions();
        }

        /// <summary>Estimates the cost of decomposing the Method from the state; the state is never modified.</summary>
        /// <param name="method">The method.</param>
        /// <param name="scratchState">A scratch state, rolled back after the estimate, also when an effect throws.</param>
        /// <returns>The estimate.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public MethodCostEstimate Estimate(Method method, WorldState scratchState)
        {
            if (method == null)
            {
                throw new ArgumentNullException(nameof(method));
            }

            if (scratchState == null)
            {
                throw new ArgumentNullException(nameof(scratchState));
            }

            _expansions = 0;
            using (scratchState.BeginTrial())
            {
                var (kind, cost) = Walk(method.Subtasks, 1, scratchState);
                return new MethodCostEstimate(
                    kind, kind == MethodCostEstimateKind.Infeasible ? CostVector.Zero(_primitiveCosts.Objectives.Count) : cost, _expansions);
            }
        }

        private (MethodCostEstimateKind Kind, CostVector Cost) Walk(IReadOnlyList<ITask> subtasks, int depth, WorldState state)
        {
            var cost = CostVector.Zero(_primitiveCosts.Objectives.Count);
            foreach (var subtask in subtasks)
            {
                if (subtask is PrimitiveTask primitive)
                {
                    if (!primitive.ArePreconditionsSatisfied(state))
                    {
                        return (MethodCostEstimateKind.Infeasible, cost);
                    }

                    cost = cost.Add(_primitiveCosts.ApplyAndMeasure(primitive, state));
                    continue;
                }

                var compound = (CompoundTask)subtask;
                if (depth > _options.MaxDepth || _expansions >= _options.MaxExpansions)
                {
                    return (MethodCostEstimateKind.Partial, cost);
                }

                var found = false;
                foreach (var method in compound.Methods)
                {
                    if (!method.IsFeasible(state))
                    {
                        continue;
                    }

                    if (_expansions >= _options.MaxExpansions)
                    {
                        return (MethodCostEstimateKind.Partial, cost);
                    }

                    _expansions++;
                    using (var trial = state.BeginTrial())
                    {
                        var (kind, nested) = Walk(method.Subtasks, depth + 1, state);
                        if (kind == MethodCostEstimateKind.Infeasible)
                        {
                            continue;
                        }

                        trial.Commit();
                        cost = cost.Add(nested);
                        if (kind == MethodCostEstimateKind.Partial)
                        {
                            return (MethodCostEstimateKind.Partial, cost);
                        }

                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    return (MethodCostEstimateKind.Infeasible, cost);
                }
            }

            return (MethodCostEstimateKind.Complete, cost);
        }
    }
}
