namespace HtnGraph.Tests.Conformance
{
    using System.Linq;
    using NUnit.Framework;

    /// <summary>Tests of the fixture replan mode.</summary>
    public class ReplanModeFixtureTests
    {
        /// <summary>A fixture without replanMode runs with full replanning, the spec's behavior.</summary>
        [Test]
        public void Runner_FixtureWithoutReplanMode_UsesFull()
        {
            Assert.That(ScenarioLoader.LoadAll().Single(scenario => scenario.Id == "01-key-door-single-plan").ReplanMode, Is.EqualTo("full"));
        }

        /// <summary>An unknown replan mode is a format error.</summary>
        [Test]
        public void Parse_UnknownReplanMode_ThrowsScenarioFormatException()
        {
            var json = System.IO.File.ReadAllText(System.IO.Path.Combine(ScenarioLoader.FixturesDirectory, "00-format-example.json"))
                .Replace("\"goal\":", "\"replanMode\": \"sometimes\", \"goal\":");

            Assert.Throws<ScenarioFormatException>(() => ScenarioLoader.Parse(json, "bad.json"));
        }
    }
}
