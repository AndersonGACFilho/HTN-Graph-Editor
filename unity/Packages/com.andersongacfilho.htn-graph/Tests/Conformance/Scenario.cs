namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>A complete conformance scenario: input and expected result.</summary>
    public sealed class Scenario
    {
        /// <summary>Creates the value with every field.</summary>
        /// <param name="id">Scenario ID; equals the file name without extension.</param>
        /// <param name="title">One-line title.</param>
        /// <param name="requires">Features the scenario needs from the harness.</param>
        /// <param name="expectedSource">"spec" when the expected result was produced by the spec, "handWritten" otherwise.</param>
        /// <param name="rationale">Why the expected result is hand-written; null when ExpectedSource is "spec".</param>
        /// <param name="domain">Domain in data form.</param>
        /// <param name="strategy">Strategy to plan with.</param>
        /// <param name="maxDepth">Planner depth limit, or null for the planner default.</param>
        /// <param name="initialState">Initial world state, in file order.</param>
        /// <param name="changes">Scripted changes ordered by update index.</param>
        /// <param name="actionScripts">Status script per primitive ID ("running", "success", "failure"); Success once exhausted.</param>
        /// <param name="goal">Conditions that end the episode with success.</param>
        /// <param name="terminal">Conditions that end the episode without success; empty when none.</param>
        /// <param name="maxTicks">Tick budget.</param>
        /// <param name="stallLimit">Consecutive failing ticks that stall the episode.</param>
        /// <param name="rewards">Scalar reward per successful primitive ID; empty when the scenario has no returns.</param>
        /// <param name="expected">Expected result.</param>
        /// <param name="replanMode">"full" (default, the spec) or "partial".</param>
        /// <param name="source">"spec" (default) or "guideline" for hand-authored expectations the spec generator skips.</param>
        /// <param name="notes">Rule-by-rule derivation of a guideline fixture, or null.</param>
        public Scenario(string id, string title, IReadOnlyList<string> requires, string expectedSource, string rationale, ScenarioDomain domain, ScenarioStrategy strategy, int? maxDepth, IReadOnlyList<KeyValuePair<string, ScenarioValue>> initialState, IReadOnlyList<ScenarioChange> changes, IReadOnlyDictionary<string, IReadOnlyList<string>> actionScripts, IReadOnlyList<ScenarioCondition> goal, IReadOnlyList<ScenarioCondition> terminal, int maxTicks, int stallLimit, IReadOnlyDictionary<string, double> rewards, ScenarioResult expected, string replanMode = "full", string source = "spec", string notes = null)
        {
            Id = id;
            Title = title;
            Requires = requires;
            ExpectedSource = expectedSource;
            Rationale = rationale;
            Domain = domain;
            Strategy = strategy;
            MaxDepth = maxDepth;
            InitialState = initialState;
            Changes = changes;
            ActionScripts = actionScripts;
            Goal = goal;
            Terminal = terminal;
            MaxTicks = maxTicks;
            StallLimit = stallLimit;
            Rewards = rewards;
            Expected = expected;
            ReplanMode = replanMode ?? "full";
            Source = source ?? "spec";
            Notes = notes;
        }

        /// <summary>Scenario ID; equals the file name without extension.</summary>
        public string Id { get; }

        /// <summary>One-line title.</summary>
        public string Title { get; }

        /// <summary>Features the scenario needs from the harness.</summary>
        public IReadOnlyList<string> Requires { get; }

        /// <summary>"spec" when the expected result was produced by the spec, "handWritten" otherwise.</summary>
        public string ExpectedSource { get; }

        /// <summary>Why the expected result is hand-written; null when ExpectedSource is "spec".</summary>
        public string Rationale { get; }

        /// <summary>Domain in data form.</summary>
        public ScenarioDomain Domain { get; }

        /// <summary>Strategy to plan with.</summary>
        public ScenarioStrategy Strategy { get; }

        /// <summary>Planner depth limit, or null for the planner default.</summary>
        public int? MaxDepth { get; }

        /// <summary>Initial world state, in file order.</summary>
        public IReadOnlyList<KeyValuePair<string, ScenarioValue>> InitialState { get; }

        /// <summary>Scripted changes ordered by update index.</summary>
        public IReadOnlyList<ScenarioChange> Changes { get; }

        /// <summary>Status script per primitive ID ("running", "success", "failure"); Success once exhausted.</summary>
        public IReadOnlyDictionary<string, IReadOnlyList<string>> ActionScripts { get; }

        /// <summary>Conditions that end the episode with success.</summary>
        public IReadOnlyList<ScenarioCondition> Goal { get; }

        /// <summary>Conditions that end the episode without success; empty when none.</summary>
        public IReadOnlyList<ScenarioCondition> Terminal { get; }

        /// <summary>Tick budget.</summary>
        public int MaxTicks { get; }

        /// <summary>Consecutive failing ticks that stall the episode.</summary>
        public int StallLimit { get; }

        /// <summary>Scalar reward per successful primitive ID; empty when the scenario has no returns.</summary>
        public IReadOnlyDictionary<string, double> Rewards { get; }

        /// <summary>Expected result.</summary>
        public ScenarioResult Expected { get; }

        /// <summary>"full" (the spec's replanning) or "partial".</summary>
        public string ReplanMode { get; }

        /// <summary>"spec" or "guideline"; the spec generator never regenerates a guideline fixture.</summary>
        public string Source { get; }

        /// <summary>Rule-by-rule derivation of a guideline fixture, or null.</summary>
        public string Notes { get; }
    }
}
