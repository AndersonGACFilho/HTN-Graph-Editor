namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Cost;
    using HtnGraph.Diagnostics;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>
    /// Orders feasible Methods by estimated cost under the agent's cost model, cheapest first; it never
    /// drops a Method. It holds a scratch state and the last estimates, so one instance belongs to one agent.
    /// </summary>
    public sealed class CostOrderedStrategy : IMethodSelectionStrategy
    {
        private readonly MethodCostEstimator _estimator;
        private readonly IHtnLogger _logger;
        private (Method Method, MethodCostEstimate Estimate)[] _lastEstimates = Array.Empty<(Method, MethodCostEstimate)>();

        /// <summary>Creates the strategy.</summary>
        /// <param name="costModel">The agent's cost model.</param>
        /// <param name="options">Lookahead limits, or null for the defaults.</param>
        /// <param name="logger">Optional sink for per-Method estimates at debug level; null logs nothing.</param>
        /// <exception cref="ArgumentNullException">costModel is null.</exception>
        public CostOrderedStrategy(CostModel costModel, CostLookaheadOptions options = null, IHtnLogger logger = null)
        {
            CostModel = costModel ?? throw new ArgumentNullException(nameof(costModel));
            Options = options ?? new CostLookaheadOptions();
            _estimator = new MethodCostEstimator(new PrimitiveCostEstimator(costModel.Objectives), Options);
            _logger = logger;
        }

        /// <summary>The agent's cost model.</summary>
        public CostModel CostModel { get; }

        /// <summary>Lookahead limits.</summary>
        public CostLookaheadOptions Options { get; }

        /// <summary>Estimates from the last OrderMethods call, in the order returned; for diagnostics.</summary>
        public IReadOnlyList<(Method Method, MethodCostEstimate Estimate)> LastEstimates => _lastEstimates;

        /// <inheritdoc/>
        public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
        {
            if (feasibleMethods == null)
            {
                throw new ArgumentNullException(nameof(feasibleMethods));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            var weights = CostModel.CurrentWeights;
            var scratch = state.Copy();
            var entries = new List<(Method Method, MethodCostEstimate Estimate, int Port)>(feasibleMethods.Count);
            for (var i = 0; i < feasibleMethods.Count; i++)
            {
                entries.Add((feasibleMethods[i], _estimator.Estimate(feasibleMethods[i], scratch), i));
            }

            entries.Sort((left, right) => Compare(left, right, weights)); // hook-allow: csharp-conventions Compare ends with the port index, a total order
            _lastEstimates = entries.Select(entry => (entry.Method, entry.Estimate)).ToArray();
            if (_logger != null && _logger.IsEnabled(HtnLogLevel.Debug))
            {
                _logger.Log(HtnLogLevel.Debug, "Task " + task?.Id + ": cost estimates ["
                    + string.Join(", ", _lastEstimates.Select(e => e.Method.Id + "=" + e.Estimate.Kind + ":" + e.Estimate.Cost)) + "]");
            }

            return entries.Select(entry => entry.Method).ToArray();
        }

        private int Compare(
            (Method Method, MethodCostEstimate Estimate, int Port) left, (Method Method, MethodCostEstimate Estimate, int Port) right, PreferenceWeights weights)
        {
            var leftInfeasible = left.Estimate.Kind == MethodCostEstimateKind.Infeasible;
            var rightInfeasible = right.Estimate.Kind == MethodCostEstimateKind.Infeasible;
            if (leftInfeasible != rightInfeasible)
            {
                return leftInfeasible ? 1 : -1;
            }

            var byCost = leftInfeasible ? 0 : CostModel.Scalarizer.Compare(left.Estimate.Cost, right.Estimate.Cost, weights);
            return byCost != 0 ? byCost : left.Port.CompareTo(right.Port);
        }
    }
}
