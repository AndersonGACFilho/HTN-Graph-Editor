namespace HtnGraph.Planning
{
    using HtnGraph.Cost;

    /// <summary>Estimated cost of applying one Method from a simulated state.</summary>
    public readonly struct MethodCostEstimate
    {
        /// <summary>Creates an estimate.</summary>
        /// <param name="kind">How complete the estimate is.</param>
        /// <param name="cost">Cost of the simulated part.</param>
        /// <param name="expansions">Method attempts spent inside the lookahead.</param>
        public MethodCostEstimate(MethodCostEstimateKind kind, CostVector cost, int expansions)
        {
            Kind = kind;
            Cost = cost;
            Expansions = expansions;
        }

        /// <summary>How complete the estimate is.</summary>
        public MethodCostEstimateKind Kind { get; }

        /// <summary>Cost of the simulated part; the zero vector when infeasible.</summary>
        public CostVector Cost { get; }

        /// <summary>Method attempts spent inside the lookahead.</summary>
        public int Expansions { get; }
    }
}
