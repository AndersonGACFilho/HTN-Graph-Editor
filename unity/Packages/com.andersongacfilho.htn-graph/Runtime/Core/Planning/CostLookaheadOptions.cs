namespace HtnGraph.Planning
{
    using System;

    /// <summary>Limits of the cost lookahead.</summary>
    public sealed class CostLookaheadOptions
    {
        /// <summary>Default nested Compound depth simulated below the estimated Method.</summary>
        public const int DefaultMaxDepth = 3;

        /// <summary>Default Method attempts per estimate.</summary>
        public const int DefaultMaxExpansions = 256;

        /// <summary>Creates options.</summary>
        /// <param name="maxDepth">Nested Compound depth simulated; 0 simulates no Compound.</param>
        /// <param name="maxExpansions">Method attempts per estimate; at least 1.</param>
        /// <exception cref="ArgumentOutOfRangeException">A limit is negative (depth) or less than 1 (expansions).</exception>
        public CostLookaheadOptions(int maxDepth = DefaultMaxDepth, int maxExpansions = DefaultMaxExpansions)
        {
            if (maxDepth < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxDepth), maxDepth, "maxDepth must be non-negative, got " + maxDepth + ".");
            }

            if (maxExpansions < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExpansions), maxExpansions, "maxExpansions must be at least 1, got " + maxExpansions + ".");
            }

            MaxDepth = maxDepth;
            MaxExpansions = maxExpansions;
        }

        /// <summary>Nested Compound depth simulated below the estimated Method.</summary>
        public int MaxDepth { get; }

        /// <summary>Method attempts per estimate.</summary>
        public int MaxExpansions { get; }
    }
}
