namespace HtnGraph.Tests.Cost
{
    using System;
    using HtnGraph.Cost;
    using NUnit.Framework;
    using static ScalarizationTestData;

    /// <summary>Tests of the lexicographic order.</summary>
    public class LexicographicScalarizerTests
    {
        private static readonly LexicographicScalarizer Scalarizer = new LexicographicScalarizer();

        /// <summary>Cautious weights look at risk first: 1 &lt; 3, plan A.</summary>
        [Test]
        public void Compare_CautiousWeights_PrefersLowRiskPlan()
        {
            Assert.That(Scalarizer.Compare(PlanA, PlanB, Cautious), Is.Negative);
        }

        /// <summary>Aggressive weights look at time first: 2 &lt; 4, plan B.</summary>
        [Test]
        public void Compare_AggressiveWeights_PrefersFastPlan()
        {
            Assert.That(Scalarizer.Compare(PlanA, PlanB, Aggressive), Is.Positive);
        }

        /// <summary>Tied weights keep index order.</summary>
        [Test]
        public void PriorityOrder_TiedWeights_OrdersByIndex()
        {
            Assert.That(Scalarizer.PriorityOrder(Weights(1, 2, 2)), Is.EqualTo(new[] { 1, 2, 0 }));
        }

        /// <summary>Zero weights are left out.</summary>
        [Test]
        public void PriorityOrder_ZeroWeight_ExcludesObjective()
        {
            Assert.That(Scalarizer.PriorityOrder(Weights(0, 1)), Is.EqualTo(new[] { 1 }));
        }

        /// <summary>Differences within tolerance compare equal.</summary>
        [Test]
        public void Compare_DifferenceWithinTolerance_ReturnsZero()
        {
            Assert.That(new LexicographicScalarizer(0.5).Compare(Vector(1.0, 2.0), Vector(1.4, 1.6), Weights(1, 1)), Is.Zero);
        }

        /// <summary>A negative tolerance is rejected.</summary>
        [Test]
        public void Constructor_NegativeTolerance_ThrowsArgumentOutOfRange()
        {
            Assert.That(
                () => new LexicographicScalarizer(-0.1),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.StartsWith("Tolerance must be finite and non-negative, got -0.1."));
        }

        /// <summary>A gain on a weighted objective makes pruning unsafe.</summary>
        [Test]
        public void IsPruningSafe_NegativeComponentWithPositiveWeight_ReturnsFalse()
        {
            Assert.That(Scalarizer.IsPruningSafe(Vector(0, -1), Weights(1, 1)), Is.False);
        }
    }
}
