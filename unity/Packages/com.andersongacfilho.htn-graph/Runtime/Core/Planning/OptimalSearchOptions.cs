namespace HtnGraph.Planning
{
    using System;
    using HtnGraph.Cost;

    /// <summary>Settings of the branch-and-bound search mode.</summary>
    public sealed class OptimalSearchOptions
    {
        /// <summary>Default Method attempts per Plan call.</summary>
        public const int DefaultMaxExpansions = 10_000;

        /// <summary>Creates the settings.</summary>
        /// <param name="costModel">Agent cost model used to compare and to decide pruning safety.</param>
        /// <param name="maxExpansions">Method attempts allowed per Plan call; at least 1.</param>
        /// <param name="timeBudget">Wall-clock limit per Plan call; null for none; must be positive when given. It makes results machine-dependent.</param>
        /// <exception cref="ArgumentNullException">costModel is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">maxExpansions is below 1, or timeBudget is not positive.</exception>
        public OptimalSearchOptions(CostModel costModel, int maxExpansions = DefaultMaxExpansions, TimeSpan? timeBudget = null)
        {
            CostModel = costModel ?? throw new ArgumentNullException(nameof(costModel));
            if (maxExpansions < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExpansions), maxExpansions, "Max expansions must be at least 1, got " + maxExpansions + ".");
            }

            if (timeBudget.HasValue && timeBudget.Value <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(timeBudget), timeBudget, "Time budget must be positive, got " + timeBudget.Value + ".");
            }

            MaxExpansions = maxExpansions;
            TimeBudget = timeBudget;
        }

        /// <summary>Agent cost model used to compare and to decide pruning safety.</summary>
        public CostModel CostModel { get; }

        /// <summary>Method attempts allowed per Plan call.</summary>
        public int MaxExpansions { get; }

        /// <summary>Wall-clock limit per Plan call, or null.</summary>
        public TimeSpan? TimeBudget { get; }
    }
}
