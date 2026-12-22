namespace HtnGraph.Tests.Conformance
{
    using System.IO;
    using System.Linq;
    using NUnit.Framework;

    /// <summary>Tests of the fixture fields added for partial replanning (#39).</summary>
    public class ScenarioSchemaTests
    {
        private const string Replan = "{\"tick\": 1, \"trigger\": \"NoPlan\", \"scope\": \"Full\", \"targetCompound\": null, \"levelsClimbed\": 0, \"excludedMethods\": [], \"spliceStart\": 0, \"discarded\": [], \"inserted\": 1}";

        /// <summary>A trigger outside ReplanTrigger is rejected.</summary>
        [Test]
        public void Schema_UnknownReplanTrigger_IsRejected()
        {
            var json = WithExpected("\"replans\": [" + Replan.Replace("NoPlan", "Sometimes") + "],");

            Assert.Throws<ScenarioFormatException>(() => ScenarioLoader.Parse(json, "00-format-example.json"));
        }

        /// <summary>A guideline fixture with notes loads.</summary>
        [Test]
        public void Schema_GuidelineSource_IsAccepted()
        {
            var json = Example().Replace("\"goal\":", "\"source\": \"guideline\", \"notes\": \"Derived by hand.\", \"goal\":");

            Assert.That(ScenarioLoader.Parse(json, "00-format-example.json").Source, Is.EqualTo("guideline"));
        }

        /// <summary>Every replan entry is read.</summary>
        [Test]
        public void Loader_ReplansField_ParsesEveryEntry()
        {
            var json = WithExpected("\"replans\": [" + Replan + ", " + Replan.Replace("\"tick\": 1", "\"tick\": 2") + "],");

            Assert.That(ScenarioLoader.Parse(json, "00-format-example.json").Expected.Replans.Select(r => r.Tick), Is.EqualTo(new[] { 1, 2 }));
        }

        private static string Example()
        {
            return File.ReadAllText(Path.Combine(ScenarioLoader.FixturesDirectory, "00-format-example.json"));
        }

        private static string WithExpected(string members)
        {
            var json = Example();
            var index = json.IndexOf("\"expected\"", System.StringComparison.Ordinal);
            var open = json.IndexOf('{', index);
            return json.Substring(0, open + 1) + members + json.Substring(open + 1);
        }
    }
}
