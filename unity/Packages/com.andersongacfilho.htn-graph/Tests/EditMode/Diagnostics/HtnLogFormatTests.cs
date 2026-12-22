namespace HtnGraph.Tests.Diagnostics
{
    using System.Globalization;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Diagnostics;
    using NUnit.Framework;

    /// <summary>Tests of the condition and id formats used by log lines.</summary>
    public class HtnLogFormatTests
    {
        /// <summary>Conditions join their own texts.</summary>
        [Test]
        public void Conditions_TwoFailures_JoinsConditionTexts()
        {
            var constraint = Constraint.Named("Ready", c => c.Greater("ammo", 0).Is("has_key", true));
            var failed = constraint.Conditions.Select(condition => new UnsatisfiedCondition(constraint, condition, null)).ToList();

            Assert.That(
                HtnLogFormat.Conditions(failed),
                Is.EqualTo("[ammo > 0, has_key = true]").And.EqualTo("[" + constraint.Conditions[0] + ", " + constraint.Conditions[1] + "]"));
        }

        /// <summary>Float values use the invariant culture.</summary>
        [Test]
        public void Conditions_FloatValue_UsesInvariantCulture()
        {
            var previous = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo("pt-BR");
            try
            {
                var constraint = Constraint.Named("Fast", c => c.Greater("speed", 1.5));
                var failed = new[] { new UnsatisfiedCondition(constraint, constraint.Conditions[0], null) };

                Assert.That(HtnLogFormat.Conditions(failed), Is.EqualTo("[speed > 1.5]"));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        /// <summary>No condition gives empty brackets.</summary>
        [Test]
        public void Conditions_Empty_ReturnsEmptyBrackets()
        {
            Assert.That(HtnLogFormat.Conditions(new UnsatisfiedCondition[0]), Is.EqualTo("[]"));
        }

        /// <summary>Ids are joined with commas.</summary>
        [Test]
        public void Ids_ThreeIds_JoinsWithCommas()
        {
            Assert.That(HtnLogFormat.Ids(new[] { "a", "b", "c" }), Is.EqualTo("[a, b, c]"));
        }
    }
}
