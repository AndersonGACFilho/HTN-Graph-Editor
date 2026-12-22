namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>Expected planning counters of one plan build (duration excluded).</summary>
    public sealed class ExpectedPlanStats
    {
        /// <summary>Feasible method IDs, in the order they were found.</summary>
        public List<string> Feasible { get; set; }

        /// <summary>Method IDs tried, in the order they were tried.</summary>
        public List<string> Tried { get; set; }

        /// <summary>Number of backtracks.</summary>
        public int Backtracks { get; set; }

        /// <summary>Deepest decomposition depth reached.</summary>
        public int MaxDepth { get; set; }
    }
}
