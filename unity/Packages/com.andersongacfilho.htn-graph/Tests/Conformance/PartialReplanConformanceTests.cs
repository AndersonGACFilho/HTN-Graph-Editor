namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using NUnit.Framework;

    /// <summary>
    /// Runs the partial-replanning fixtures (#39) and checks their replans and aborts; the other aspects of the
    /// same fixtures run in ConformanceTests.
    /// </summary>
    public class PartialReplanConformanceTests
    {
        /// <summary>The replans and aborts of a partial-replanning case match the hand-derived expectation.</summary>
        /// <param name="scenario">The fixture.</param>
        [TestCaseSource(nameof(PartialCases))]
        public void Fixture_PartialReplanCase_MatchesExpectations(Scenario scenario)
        {
            var actual = new PluginConformanceHarness().Run(scenario);

            Assert.That(Serialize(actual), Is.EqualTo(Serialize(scenario.Expected)));
        }

        private static IEnumerable<TestCaseData> PartialCases()
        {
            return ScenarioLoader.LoadAll()
                .Where(scenario => scenario.Id.StartsWith("partial-", System.StringComparison.Ordinal))
                .Select(scenario => new TestCaseData(scenario).SetName(CaseName(scenario.Id)));
        }

        /// <summary>partial-01-inner-infeasible becomes P01_InnerInfeasible.</summary>
        private static string CaseName(string id)
        {
            var parts = id.Split('-');
            return "P" + parts[1] + "_" + string.Concat(parts.Skip(2).Select(word => char.ToUpper(word[0], CultureInfo.InvariantCulture) + word.Substring(1)));
        }

        private static string Serialize(ScenarioResult result)
        {
            return ScenarioResultSerializer.Serialize(new { result.Replans, result.Aborts });
        }
    }
}
