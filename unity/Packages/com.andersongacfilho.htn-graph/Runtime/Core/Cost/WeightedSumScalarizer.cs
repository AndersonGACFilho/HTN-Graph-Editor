namespace HtnGraph.Cost
{
    /// <summary>Sum of weight times cost, in index order; stateless and thread-safe.</summary>
    public sealed class WeightedSumScalarizer : IScalarValueScalarizer
    {
        /// <inheritdoc/>
        public string Name => "Weighted sum";

        /// <inheritdoc/>
        public double Scalarize(CostVector cost, PreferenceWeights weights)
        {
            PreferenceWeights.RequireSameLength(cost, weights);
            var sum = 0.0;
            for (var i = 0; i < cost.Count; i++)
            {
                sum += weights[i] * cost[i];
            }

            return sum;
        }

        /// <inheritdoc/>
        public int Compare(CostVector left, CostVector right, PreferenceWeights weights)
        {
            PreferenceWeights.RequireSameLength(right, weights);
            return Scalarize(left, weights).CompareTo(Scalarize(right, weights));
        }

        /// <inheritdoc/>
        public bool IsPruningSafe(CostVector stepCost, PreferenceWeights weights)
        {
            return Scalarize(stepCost, weights) >= 0;
        }
    }
}
