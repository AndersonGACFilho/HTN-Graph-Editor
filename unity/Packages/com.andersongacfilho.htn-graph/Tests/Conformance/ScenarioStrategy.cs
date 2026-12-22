namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>Method selection strategy a scenario runs with.</summary>
    public sealed class ScenarioStrategy
    {
        /// <summary>Creates the value with every field.</summary>
        /// <param name="kind">Strategy kind: "depthFirst" or "declaredHeuristic".</param>
        /// <param name="scores">Declared scores; empty unless Kind is "declaredHeuristic".</param>
        public ScenarioStrategy(string kind, IReadOnlyList<ScenarioScore> scores)
        {
            Kind = kind;
            Scores = scores;
        }

        /// <summary>Strategy kind: "depthFirst" or "declaredHeuristic".</summary>
        public string Kind { get; }

        /// <summary>Declared scores; empty unless Kind is "declaredHeuristic".</summary>
        public IReadOnlyList<ScenarioScore> Scores { get; }
    }
}
