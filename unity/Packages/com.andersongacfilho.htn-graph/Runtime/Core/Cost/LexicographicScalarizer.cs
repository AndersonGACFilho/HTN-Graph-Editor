namespace HtnGraph.Cost
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>Compares objectives one at a time, in decreasing weight order; stateless and thread-safe.</summary>
    public sealed class LexicographicScalarizer : IScalarizer
    {
        /// <summary>Creates the scalarizer.</summary>
        /// <param name="tolerance">Differences at or below this value count as equal; must be finite and non-negative. Above 0 the order is not transitive.</param>
        /// <exception cref="ArgumentOutOfRangeException">The tolerance is negative or not finite.</exception>
        public LexicographicScalarizer(double tolerance = 0.0)
        {
            if (double.IsNaN(tolerance) || double.IsInfinity(tolerance) || tolerance < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(tolerance), tolerance, "Tolerance must be finite and non-negative, got " + tolerance.ToString("R", CultureInfo.InvariantCulture) + ".");
            }

            Tolerance = tolerance;
        }

        /// <summary>Equality tolerance per component.</summary>
        public double Tolerance { get; }

        /// <inheritdoc/>
        public string Name => "Lexicographic";

        /// <summary>Objective indices in priority order for the given weights (zero weights excluded): weight descending, ties by index.</summary>
        /// <param name="weights">The preference.</param>
        /// <returns>The indices.</returns>
        public IReadOnlyList<int> PriorityOrder(PreferenceWeights weights)
        {
            return Enumerable.Range(0, weights.Count)
                .Where(i => weights[i] > 0)
                .OrderByDescending(i => weights[i])
                .ThenBy(i => i)
                .ToList();
        }

        /// <inheritdoc/>
        public int Compare(CostVector left, CostVector right, PreferenceWeights weights)
        {
            PreferenceWeights.RequireSameLength(left, weights);
            PreferenceWeights.RequireSameLength(right, weights);
            foreach (var i in PriorityOrder(weights))
            {
                var difference = left[i] - right[i];
                if (Math.Abs(difference) > Tolerance)
                {
                    return Math.Sign(difference);
                }
            }

            return 0;
        }

        /// <inheritdoc/>
        public bool IsPruningSafe(CostVector stepCost, PreferenceWeights weights)
        {
            return ChebyshevScalarizer.NonNegativeWherePositive(stepCost, weights);
        }
    }
}
