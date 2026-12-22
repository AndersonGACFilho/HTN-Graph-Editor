namespace HtnGraph.Tests.Planning
{
    using System;
    using HtnGraph.Cost;
    using HtnGraph.Planning;
    using NUnit.Framework;
    using static BranchAndBoundTestData;

    /// <summary>Tests of the branch-and-bound settings.</summary>
    public class OptimalSearchOptionsTests
    {
        /// <summary>Zero expansions are rejected.</summary>
        [Test]
        public void Constructor_ZeroExpansions_ThrowsArgumentOutOfRange()
        {
            Assert.That(
                () => new OptimalSearchOptions(Model(), 0),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.StartsWith("Max expansions must be at least 1, got 0."));
        }

        /// <summary>A zero time budget is rejected.</summary>
        [Test]
        public void Constructor_NonPositiveTimeBudget_ThrowsArgumentOutOfRange()
        {
            Assert.That(
                () => new OptimalSearchOptions(Model(), 10, TimeSpan.Zero),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.StartsWith("Time budget must be positive, got 00:00:00."));
        }

        private static CostModel Model()
        {
            return new CostModel(TimeOnly, new WeightedSumScalarizer(), new FixedPreference(PreferenceWeights.Uniform(1)));
        }
    }
}
