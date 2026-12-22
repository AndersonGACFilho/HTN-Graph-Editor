namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;

    /// <summary>Cost of one Plan call.</summary>
    public sealed class PlanningStats
    {
        /// <summary>Creates the stats.</summary>
        /// <param name="duration">Wall-clock time spent inside Plan.</param>
        /// <param name="feasibleMethodIds">Feasible method ids of every expansion, in expansion order.</param>
        /// <param name="triedMethodIds">Attempted method ids, in attempt order.</param>
        /// <param name="backtracks">Attempts whose decomposition failed.</param>
        /// <param name="maxDepth">Deepest compound task expanded.</param>
        /// <exception cref="ArgumentNullException">A list is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A count is negative.</exception>
        public PlanningStats(
            TimeSpan duration, IReadOnlyList<string> feasibleMethodIds, IReadOnlyList<string> triedMethodIds, int backtracks, int maxDepth)
        {
            FeasibleMethodIds = new ReadOnlyCollection<string>((feasibleMethodIds ?? throw new ArgumentNullException(nameof(feasibleMethodIds))).ToArray());
            TriedMethodIds = new ReadOnlyCollection<string>((triedMethodIds ?? throw new ArgumentNullException(nameof(triedMethodIds))).ToArray());
            Backtracks = backtracks >= 0 ? backtracks : throw new ArgumentOutOfRangeException(nameof(backtracks), backtracks, "Must not be negative.");
            MaxDepth = maxDepth >= 0 ? maxDepth : throw new ArgumentOutOfRangeException(nameof(maxDepth), maxDepth, "Must not be negative.");
            Duration = duration;
        }

        /// <summary>Wall-clock time spent inside Plan.</summary>
        public TimeSpan Duration { get; }

        /// <summary>Ids of the feasible methods of every expanded compound task, failed branches included, in expansion order.</summary>
        public IReadOnlyList<string> FeasibleMethodIds { get; }

        /// <summary>Ids of the methods the planner attempted, in attempt order.</summary>
        public IReadOnlyList<string> TriedMethodIds { get; }

        /// <summary>Attempted methods whose decomposition failed.</summary>
        public int Backtracks { get; }

        /// <summary>Deepest compound task expanded; 0 when only roots or nothing were expanded.</summary>
        public int MaxDepth { get; }
    }
}
