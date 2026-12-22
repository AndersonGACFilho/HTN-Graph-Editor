namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>Names of the features a scenario can require.</summary>
    public static class ConformanceFeatures
    {
        /// <summary>Building plans from roots with backtracking.</summary>
        public const string Planning = "planning";

        /// <summary>Running the agent tick loop with plan validation and replanning.</summary>
        public const string Execution = "execution";

        /// <summary>The declared heuristic method selection strategy.</summary>
        public const string DeclaredHeuristic = "declaredHeuristic";

        /// <summary>Planning counters and the episode planning cost.</summary>
        public const string PlanningCost = "planningCost";

        /// <summary>A planner depth limit.</summary>
        public const string DepthLimit = "depthLimit";

        /// <summary>Method returns computed from rewards.</summary>
        public const string Returns = "returns";

        /// <summary>Every known feature name.</summary>
        public static IReadOnlyCollection<string> All { get; } = new[]
        {
            Planning, Execution, DeclaredHeuristic, PlanningCost, DepthLimit, Returns,
        };
    }
}
