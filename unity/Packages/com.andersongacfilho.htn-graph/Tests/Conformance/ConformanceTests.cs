namespace HtnGraph.Tests.Conformance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using NUnit.Framework;

    /// <summary>
    /// Runs every fixture against the conformance harness, one case per aspect of the expected
    /// result; cases are ignored while no harness or a required feature is missing.
    /// </summary>
    public class ConformanceTests
    {
        private static readonly Dictionary<string, ScenarioResult> Results =
            new Dictionary<string, ScenarioResult>(StringComparer.Ordinal);

        /// <summary>End reason, tick count and success match the expectation.</summary>
        /// <param name="scenario">The fixture.</param>
        [TestCaseSource(nameof(EndCases))]
        public void ScenarioEnd_RunByHarness_MatchesExpected(Scenario scenario)
        {
            var actual = Run(scenario);

            Assert.That(Serialize(EndOf(actual)), Is.EqualTo(Serialize(EndOf(scenario.Expected))));
        }

        /// <summary>The decompositions of every plan built match the expectation.</summary>
        /// <param name="scenario">The fixture.</param>
        [TestCaseSource(nameof(PlansCases))]
        public void ScenarioPlans_RunByHarness_MatchExpected(Scenario scenario)
        {
            var actual = Run(scenario);

            Assert.That(Serialize(actual.Plans), Is.EqualTo(Serialize(scenario.Expected.Plans)));
        }

        /// <summary>The planning counters of every plan built match the expectation.</summary>
        /// <param name="scenario">The fixture.</param>
        [TestCaseSource(nameof(PlanStatsCases))]
        public void ScenarioPlanStats_RunByHarness_MatchExpected(Scenario scenario)
        {
            var actual = Run(scenario);

            Assert.That(Serialize(actual.PlanStats), Is.EqualTo(Serialize(scenario.Expected.PlanStats)));
        }

        /// <summary>The planning cost of the episode matches the expectation.</summary>
        /// <param name="scenario">The fixture.</param>
        [TestCaseSource(nameof(CostCases))]
        public void ScenarioCost_RunByHarness_MatchesExpected(Scenario scenario)
        {
            var actual = Run(scenario);

            Assert.That(Serialize(actual.Cost), Is.EqualTo(Serialize(scenario.Expected.Cost)));
        }

        /// <summary>The record of every tick matches the expectation.</summary>
        /// <param name="scenario">The fixture.</param>
        [TestCaseSource(nameof(TickLogCases))]
        public void ScenarioTickLog_RunByHarness_MatchesExpected(Scenario scenario)
        {
            var actual = Run(scenario);

            Assert.That(Serialize(actual.TickLog), Is.EqualTo(Serialize(scenario.Expected.TickLog)));
        }

        /// <summary>The method returns of every plan segment match the expectation.</summary>
        /// <param name="scenario">The fixture.</param>
        [TestCaseSource(nameof(ReturnsCases))]
        public void ScenarioReturns_RunByHarness_MatchExpected(Scenario scenario)
        {
            var actual = Run(scenario);

            Assert.That(Serialize(actual.Returns), Is.EqualTo(Serialize(scenario.Expected.Returns)));
        }

        private static IEnumerable<TestCaseData> EndCases()
        {
            return Cases(nameof(ScenarioEnd_RunByHarness_MatchesExpected), scenario => true);
        }

        private static IEnumerable<TestCaseData> PlansCases()
        {
            return Cases(nameof(ScenarioPlans_RunByHarness_MatchExpected), scenario => true);
        }

        private static IEnumerable<TestCaseData> PlanStatsCases()
        {
            return Cases(nameof(ScenarioPlanStats_RunByHarness_MatchExpected), scenario => true);
        }

        private static IEnumerable<TestCaseData> CostCases()
        {
            return Cases(nameof(ScenarioCost_RunByHarness_MatchesExpected), scenario => true);
        }

        private static IEnumerable<TestCaseData> TickLogCases()
        {
            return Cases(nameof(ScenarioTickLog_RunByHarness_MatchesExpected), scenario => true);
        }

        private static IEnumerable<TestCaseData> ReturnsCases()
        {
            return Cases(
                nameof(ScenarioReturns_RunByHarness_MatchExpected),
                scenario => scenario.Expected.Returns != null);
        }

        private static IEnumerable<TestCaseData> Cases(string testName, Func<Scenario, bool> hasAspect)
        {
            var cases = ScenarioLoader.LoadAll()
                .Where(hasAspect)
                .Select(scenario => new TestCaseData(scenario).SetName(testName + "(" + scenario.Id + ")"))
                .ToList();
            if (cases.Count == 0)
            {
                // NUnit fails a parametrized test with no cases; report the empty aspect as ignored.
                cases.Add(new TestCaseData(new object[] { null }).SetName(testName + "(none)")
                    .Ignore("No fixture has this aspect yet"));
            }

            return cases;
        }

        private static ScenarioResult Run(Scenario scenario)
        {
            var harness = HarnessLocator.Find();
            if (harness == null)
            {
                Assert.Ignore("No conformance harness yet");
            }

            var missing = scenario.Requires.Where(feature => !harness.Features.Contains(feature)).ToList();
            if (missing.Count > 0)
            {
                Assert.Ignore("The harness lacks the features: " + string.Join(", ", missing));
            }

            if (!Results.TryGetValue(scenario.Id, out var result))
            {
                result = harness.Run(scenario);
                Results.Add(scenario.Id, result);
            }

            return result;
        }

        private static object EndOf(ScenarioResult result)
        {
            return new { result.End, result.Ticks, result.Succeeded };
        }

        private static string Serialize(object part)
        {
            return ScenarioResultSerializer.Serialize(part);
        }
    }
}
