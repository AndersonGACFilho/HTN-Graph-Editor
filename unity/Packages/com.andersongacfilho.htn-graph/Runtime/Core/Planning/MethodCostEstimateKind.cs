namespace HtnGraph.Planning
{
    /// <summary>How complete a Method cost estimate is.</summary>
    public enum MethodCostEstimateKind
    {
        /// <summary>Every subtask was simulated.</summary>
        Complete,

        /// <summary>The lookahead budget or depth ran out; the cost covers the simulated prefix only.</summary>
        Partial,

        /// <summary>No decomposition was found within the lookahead.</summary>
        Infeasible,
    }
}
