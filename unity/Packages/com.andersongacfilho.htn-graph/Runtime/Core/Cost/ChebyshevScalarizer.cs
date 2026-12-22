namespace HtnGraph.Cost
{
    using System;

    /// <summary>Largest weighted distance from a reference point, over objectives with positive weight; stateless and thread-safe.</summary>
    public sealed class ChebyshevScalarizer : IScalarValueScalarizer
    {
        /// <summary>Uses the zero vector as reference.</summary>
        public ChebyshevScalarizer()
        {
        }

        /// <summary>Uses the given reference point (ideal cost).</summary>
        /// <param name="reference">The reference point.</param>
        public ChebyshevScalarizer(CostVector reference)
        {
            Reference = reference;
        }

        /// <summary>The reference point; default when the zero vector is used.</summary>
        public CostVector Reference { get; }

        /// <inheritdoc/>
        public string Name => "Chebyshev";

        /// <inheritdoc/>
        public double Scalarize(CostVector cost, PreferenceWeights weights)
        {
            PreferenceWeights.RequireSameLength(cost, weights);
            var hasReference = Reference.Count > 0;
            if (hasReference && Reference.Count != cost.Count)
            {
                throw new ArgumentException("Cost and reference have different lengths: " + cost.Count + " and " + Reference.Count + ".");
            }

            var max = double.NegativeInfinity;
            for (var i = 0; i < cost.Count; i++)
            {
                if (weights[i] > 0)
                {
                    max = Math.Max(max, weights[i] * (cost[i] - (hasReference ? Reference[i] : 0.0)));
                }
            }

            return double.IsNegativeInfinity(max) ? 0.0 : max;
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
            return NonNegativeWherePositive(stepCost, weights);
        }

        internal static bool NonNegativeWherePositive(CostVector stepCost, PreferenceWeights weights)
        {
            PreferenceWeights.RequireSameLength(stepCost, weights);
            for (var i = 0; i < stepCost.Count; i++)
            {
                if (weights[i] > 0 && stepCost[i] < 0)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
