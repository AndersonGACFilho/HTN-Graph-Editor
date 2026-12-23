namespace HtnGraph.Tests.Conformance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.Tests.Support;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>
    /// Parity of the native planner with the C# core on every conformance fixture (#65): the fixture's
    /// domain, roots, strategy, depth limit and initial state are planned once by the C# core's
    /// <see cref="Planner"/> and once by the native core's planner behind the same API, with and without
    /// subscribers, and both give the same plan, records, candidates and failed methods, roots, final state,
    /// events and planning cost (<see cref="PlannerParity"/>). The fixture's first plan is decided by these
    /// inputs alone; execution and replanning are not native yet (#66, #68).
    /// </summary>
    public class PlannerFixtureParityTests
    {
        /// <summary>The first plan of a fixture gives the same text through both planners.</summary>
        /// <param name="scenario">The fixture.</param>
        /// <param name="subscribe">Whether the events are subscribed and the cost recorded.</param>
        [TestCaseSource(nameof(Cases))]
        public void FirstPlan_NativeCore_MatchesTheCSharpCore(Scenario scenario, bool subscribe)
        {
            var managed = Run(scenario, subscribe, false);
            var native = Run(scenario, subscribe, true);

            Assert.That(native, Is.EqualTo(managed));
        }

        private static IEnumerable<TestCaseData> Cases()
        {
            foreach (var scenario in ScenarioLoader.LoadAll())
            {
                foreach (var subscribe in new[] { true, false })
                {
                    yield return new TestCaseData(scenario, subscribe)
                        .SetName("FirstPlan_NativeCore_MatchesTheCSharpCore(" + scenario.Id + (subscribe ? ", subscribed" : string.Empty) + ")");
                }
            }
        }

        private static string Run(Scenario scenario, bool subscribe, bool native)
        {
            return PlannerParity.Outcome(() =>
            {
                var (domain, roots) = ScenarioDomainFactory.Build(scenario);
                var strategy = Strategy(scenario);
                var options = scenario.MaxDepth.HasValue ? new PlannerOptions(scenario.MaxDepth.Value) : null;
                using IPlannerUnderTest planner = native
                    ? new NativePlannerUnderTest(domain, null, strategy, options)
                    : (IPlannerUnderTest)new ManagedPlannerUnderTest(domain, strategy, options);
                return PlannerParity.Run(planner, roots, () => State(scenario), 2, subscribe);
            });
        }

        private static WorldState State(Scenario scenario)
        {
            var state = new WorldState();
            foreach (var fact in scenario.InitialState)
            {
                state.Set(fact.Key, ScenarioDomainFactory.ToWorldValue(fact.Value));
            }

            return state;
        }

        // The strategies of the plugin harness (PluginConformanceHarness).
        private static IMethodSelectionStrategy Strategy(Scenario scenario)
        {
            var kind = scenario.Strategy?.Kind ?? "depthFirst";
            switch (kind)
            {
                case "depthFirst":
                    return new DepthFirstStrategy();
                case "declaredHeuristic":
                    return new DeclaredHeuristicStrategy(scenario.Strategy.Scores.ToDictionary(
                        score => score.MethodId,
                        score => score.Constant.HasValue ? MethodScores.Constant(score.Constant.Value) : MethodScores.FromKey(score.StateKey),
                        StringComparer.Ordinal));
                default:
                    throw new InvalidOperationException("Scenario '" + scenario.Id + "' uses strategy kind '" + kind + "'.");
            }
        }
    }
}
