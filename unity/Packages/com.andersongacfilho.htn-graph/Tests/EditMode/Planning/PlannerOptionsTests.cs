namespace HtnGraph.Tests.Planning
{
    using System;
    using HtnGraph.Planning;
    using NUnit.Framework;

    /// <summary>Tests of the planner limits.</summary>
    public class PlannerOptionsTests
    {
        /// <summary>The default depth limit is 64.</summary>
        [Test]
        public void Constructor_Default_MaxDepthIsSixtyFour()
        {
            Assert.That(new PlannerOptions().MaxDepth, Is.EqualTo(64));
        }

        /// <summary>Zero is below the lower bound.</summary>
        [Test]
        public void Constructor_Zero_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlannerOptions(0));
        }

        /// <summary>Above 1024 is rejected.</summary>
        [Test]
        public void Constructor_AboveMaxSupportedDepth_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlannerOptions(PlannerOptions.MaxSupportedDepth + 1));
        }
    }
}
