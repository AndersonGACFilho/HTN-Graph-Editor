namespace HtnGraph.Tests.Conformance
{
    /// <summary>Expected planning cost of the episode (durations excluded).</summary>
    public sealed class ExpectedPlanningCost
    {
        /// <summary>Plans built in the episode.</summary>
        public int PlansBuilt { get; set; }

        /// <summary>Plans built after the first one.</summary>
        public int Replans { get; set; }

        /// <summary>Feasible methods found, summed over the plans.</summary>
        public int Feasible { get; set; }

        /// <summary>Methods tried, summed over the plans.</summary>
        public int Tried { get; set; }

        /// <summary>Backtracks, summed over the plans.</summary>
        public int Backtracks { get; set; }

        /// <summary>Deepest decomposition depth over the plans.</summary>
        public int MaxDepth { get; set; }

        /// <summary>Compounds that had more than one feasible method.</summary>
        public int Decisions { get; set; }
    }
}
