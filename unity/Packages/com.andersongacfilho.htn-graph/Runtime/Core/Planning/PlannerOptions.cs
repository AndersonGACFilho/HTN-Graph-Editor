namespace HtnGraph.Planning
{
    using System;

    /// <summary>Limits that keep one planning call bounded.</summary>
    public sealed class PlannerOptions
    {
        /// <summary>Default number of nested compound-task levels a plan may expand.</summary>
        public const int DefaultMaxDepth = 64;

        /// <summary>Largest accepted value for <see cref="MaxDepth"/>.</summary>
        public const int MaxSupportedDepth = 1024;

        /// <summary>Creates options with the given depth limit.</summary>
        /// <param name="maxDepth">Compound tasks are expanded only below this depth.</param>
        /// <param name="optimalSearch">Branch-and-bound settings; null keeps the first-found search.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDepth"/> is outside [1, MaxSupportedDepth].</exception>
        public PlannerOptions(int maxDepth = DefaultMaxDepth, OptimalSearchOptions optimalSearch = null)
        {
            if (maxDepth < 1 || maxDepth > MaxSupportedDepth)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxDepth), maxDepth, "MaxDepth must lie in [1, " + MaxSupportedDepth + "], got " + maxDepth + ".");
            }

            MaxDepth = maxDepth;
            OptimalSearch = optimalSearch;
        }

        /// <summary>A compound task is expanded only when its depth is lower than this value.</summary>
        public int MaxDepth { get; }

        /// <summary>Branch-and-bound settings; null keeps the first-found depth-first search.</summary>
        public OptimalSearchOptions OptimalSearch { get; }
    }
}
