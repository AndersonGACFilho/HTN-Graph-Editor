namespace HtnGraph.Tests.Preferences
{
    using HtnGraph.Preferences;
    using NUnit.Framework;
    using static PreferenceTestData;

    /// <summary>Tests of the fixed profile source.</summary>
    public class FixedProfileSourceTests
    {
        /// <summary>The context is ignored.</summary>
        [Test]
        public void Evaluate_DifferentContexts_ReturnsSameWeights()
        {
            var source = new FixedProfileSource(Cautious);

            Assert.That(
                source.Evaluate(Context(State(("health", 10))), Objectives).Weights,
                Is.EqualTo(source.Evaluate(Context(State(("health", 90))), Objectives).Weights));
        }

        /// <summary>The reason is the profile name.</summary>
        [Test]
        public void Evaluate_Always_ReasonIsProfileName()
        {
            Assert.That(new FixedProfileSource(Cautious).Evaluate(Context(State()), Objectives).Reason, Is.EqualTo("Cautious"));
        }
    }
}
