namespace HtnGraph.Tests.Execution
{
    using System;
    using HtnGraph.Execution;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the persistence replan policy.</summary>
    public class PersistenceReplanPolicyTests
    {
        /// <summary>Below the required ticks the agent continues.</summary>
        [Test]
        public void ShouldReplan_BelowRequiredTicks_ReturnsContinue()
        {
            Assert.That(new PersistenceReplanPolicy(3).ShouldReplan(Context(2)), Is.EqualTo(ReplanDecision.Continue));
        }

        /// <summary>At the required ticks the agent replans.</summary>
        [Test]
        public void ShouldReplan_AtRequiredTicks_ReturnsReplan()
        {
            Assert.That(new PersistenceReplanPolicy(3).ShouldReplan(Context(3)), Is.EqualTo(ReplanDecision.Replan));
        }

        /// <summary>One required tick behaves like the immediate policy.</summary>
        [Test]
        public void ShouldReplan_RequiredTicksOne_ReturnsReplan()
        {
            Assert.That(new PersistenceReplanPolicy(1).ShouldReplan(Context(1)), Is.EqualTo(ReplanDecision.Replan));
        }

        /// <summary>Zero required ticks are rejected.</summary>
        [Test]
        public void Constructor_ZeroTicks_ThrowsArgumentOutOfRange()
        {
            Assert.That(
                () => new PersistenceReplanPolicy(0),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.StartsWith("Required ticks must be at least 1, got 0."));
        }

        /// <summary>The reason states how long the violation held.</summary>
        [Test]
        public void ShouldReplan_BelowRequiredTicks_ExplainsHeldTicks()
        {
            var context = Context(2);
            new PersistenceReplanPolicy(3).ShouldReplan(context);

            Assert.That(context.Reason, Is.EqualTo("violation held 2 of 3 ticks"));
        }

        private static ReplanPolicyContext Context(int ticks)
        {
            return new ReplanPolicyContext(null, ticks, ExecutablePlan.Empty, new WorldState(), null);
        }
    }
}
