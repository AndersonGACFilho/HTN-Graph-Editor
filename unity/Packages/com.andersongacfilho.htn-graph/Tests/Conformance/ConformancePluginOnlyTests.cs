namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Execution;
    using NUnit.Framework;

    /// <summary>Plugin-only checks on the fixtures: aborts, depth limits, determinism and validation on every tick.</summary>
    public class ConformancePluginOnlyTests
    {
        /// <summary>Case 3 aborts take_detour exactly once, on tick 2.</summary>
        [Test]
        public void SafeRouteInvariant_Tick2_AbortsTakeDetourOnce()
        {
            var harness = new PluginConformanceHarness();
            harness.Run(Load("03-safe-route-invariant"));

            Assert.That(harness.LastObservations.Aborts, Is.EqualTo(new[] { new KeyValuePair<int, string>(2, "take_detour") }));
        }

        /// <summary>Case 5 stops with NoPlan at depth limit 8.</summary>
        [Test]
        public void RecursionDepthLimit_MaxDepthEight_StopsWithNoPlan()
        {
            var harness = new PluginConformanceHarness();
            harness.Run(Load("05-recursion-depth-limit"));

            Assert.That(harness.LastObservations.StopReason, Is.EqualTo(AgentStopReason.NoPlan));
        }

        /// <summary>Case 5 with depth limit 1024 completes without overflowing the stack.</summary>
        [Test]
        public void RecursionDepthLimit_MaxDepth1024_CompletesWithoutStackOverflow()
        {
            var s = Load("05-recursion-depth-limit");
            var deep = new Scenario(
                s.Id, s.Title, s.Requires, s.ExpectedSource, s.Rationale, s.Domain, s.Strategy, 1024, s.InitialState, s.Changes,
                s.ActionScripts, s.Goal, s.Terminal, s.MaxTicks, s.StallLimit, s.Rewards, s.Expected);

            Assert.That(new PluginConformanceHarness().Run(deep).End, Is.EqualTo("no_plan"));
        }

        /// <summary>Running a fixture twice gives identical results.</summary>
        /// <param name="scenario">The fixture.</param>
        [TestCaseSource(nameof(Fixtures))]
        public void AnyScenario_RunTwice_ProducesIdenticalResults(Scenario scenario)
        {
            var first = ScenarioResultSerializer.Serialize(new PluginConformanceHarness().Run(scenario));

            Assert.That(ScenarioResultSerializer.Serialize(new PluginConformanceHarness().Run(scenario)), Is.EqualTo(first));
        }

        /// <summary>Validating on every tick gives the spec's tick log.</summary>
        /// <param name="scenario">The fixture.</param>
        [TestCaseSource(nameof(Fixtures))]
        public void AnyScenario_ValidateEveryTick_MatchesExpectedTickLog(Scenario scenario)
        {
            var result = new PluginConformanceHarness { ValidateOnlyWhenChanged = false }.Run(scenario);

            Assert.That(ScenarioResultSerializer.Serialize(result.TickLog), Is.EqualTo(ScenarioResultSerializer.Serialize(scenario.Expected.TickLog)));
        }

        private static IEnumerable<TestCaseData> Fixtures()
        {
            return ScenarioLoader.LoadAll().Select(scenario => new TestCaseData(scenario).SetName("{m}(" + scenario.Id + ")"));
        }

        private static Scenario Load(string id)
        {
            return ScenarioLoader.LoadAll().Single(scenario => scenario.Id == id);
        }
    }
}
