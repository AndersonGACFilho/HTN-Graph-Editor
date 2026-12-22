namespace HtnGraph.Cost
{
    /// <summary>Orders cost vectors under a preference; lower is better.</summary>
    public interface IScalarizer
    {
        /// <summary>Display name, such as "Weighted sum".</summary>
        string Name { get; }

        /// <summary>Negative when <paramref name="left"/> is better, positive when worse, 0 when equivalent.</summary>
        /// <param name="left">A cost.</param>
        /// <param name="right">Another cost.</param>
        /// <param name="weights">The preference.</param>
        /// <returns>The comparison.</returns>
        /// <exception cref="System.ArgumentException">Vector and weight lengths differ.</exception>
        int Compare(CostVector left, CostVector right, PreferenceWeights weights);

        /// <summary>Whether adding this step cost to any partial cost can never make it better under this scalarizer.</summary>
        /// <param name="stepCost">The cost of one step.</param>
        /// <param name="weights">The preference.</param>
        /// <returns>Whether pruning on partial costs stays safe.</returns>
        /// <exception cref="System.ArgumentException">Vector and weight lengths differ.</exception>
        bool IsPruningSafe(CostVector stepCost, PreferenceWeights weights);
    }
}
