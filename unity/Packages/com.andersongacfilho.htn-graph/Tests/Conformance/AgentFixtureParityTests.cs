namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;
    using System.Linq;
    using NUnit.Framework;

    /// <summary>
    /// Parity of the native agent with the C# core on the conformance fixtures without partial replanning (#68): each
    /// fixture runs end to end through the plugin harness once with the C# core's agent and once with
    /// <c>NativeCoreAgent</c> (planning through <c>NativeCorePlanner</c>, the cost summed from its C# events), and the
    /// native run gives the whole result of the C# run (ends, plans, planning counters, cost, tick log, returns,
    /// replans, aborts) and the fixture's expected aspects, which the C# conformance tests assert.
    /// </summary>
    public class AgentFixtureParityTests
    {
        /// <summary>The native agent's episode result equals the C# agent's, field for field.</summary>
        /// <param name="scenario">The fixture.</param>
        [TestCaseSource(nameof(Cases))]
        public void Episode_NativeAgent_MatchesTheCSharpAgent(Scenario scenario)
        {
            var managed = ScenarioResultSerializer.Serialize(new PluginConformanceHarness().Run(scenario));
            var native = ScenarioResultSerializer.Serialize(new PluginConformanceHarness { NativeAgent = true }.Run(scenario));

            Assert.That(native, Is.EqualTo(managed));
        }

        /// <summary>The native agent's episode gives the fixture's expected end, plans, counters, cost, tick log and returns.</summary>
        /// <param name="scenario">The fixture.</param>
        [TestCaseSource(nameof(ExpectedCases))]
        public void Episode_NativeAgent_MatchesTheFixture(Scenario scenario)
        {
            var native = new PluginConformanceHarness { NativeAgent = true }.Run(scenario);

            Assert.That(Aspects(native, scenario.Expected), Is.EqualTo(Aspects(scenario.Expected, scenario.Expected)));
        }

        // The aspects ConformanceTests asserts (returns only where the fixture gives them).
        private static string Aspects(ScenarioResult result, ScenarioResult expected)
        {
            return ScenarioResultSerializer.Serialize(new
            {
                result.End,
                result.Ticks,
                result.Succeeded,
                result.Plans,
                result.PlanStats,
                result.Cost,
                result.TickLog,
                Returns = expected.Returns != null ? result.Returns : null,
            });
        }

        private static IEnumerable<Scenario> Scenarios()
        {
            return ScenarioLoader.LoadAll().Where(scenario => scenario.ReplanMode != "partial" && !scenario.Id.StartsWith("partial-", System.StringComparison.Ordinal));
        }

        private static IEnumerable<TestCaseData> Cases()
        {
            return Scenarios().Select(scenario => new TestCaseData(scenario).SetName("Episode_NativeAgent_MatchesTheCSharpAgent(" + scenario.Id + ")"));
        }

        private static IEnumerable<TestCaseData> ExpectedCases()
        {
            return Scenarios()
                .Where(scenario => scenario.Expected != null)
                .Select(scenario => new TestCaseData(scenario).SetName("Episode_NativeAgent_MatchesTheFixture(" + scenario.Id + ")"));
        }
    }
}
