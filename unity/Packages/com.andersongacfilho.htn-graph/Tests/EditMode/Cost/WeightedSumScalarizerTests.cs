namespace HtnGraph.Tests.Cost
{
    using HtnGraph.Cost;
    using NUnit.Framework;
    using static ScalarizationTestData;

    /// <summary>Tests of the weighted sum.</summary>
    public class WeightedSumScalarizerTests
    {
        private static readonly WeightedSumScalarizer Scalarizer = new WeightedSumScalarizer();

        /// <summary>Cautious weights prefer the low-risk plan A.</summary>
        [Test]
        public void Compare_CautiousWeights_PrefersLowRiskPlan()
        {
            Assert.That(Scalarizer.Compare(PlanA, PlanB, Cautious), Is.Negative);
        }

        /// <summary>Aggressive weights prefer the fast plan B.</summary>
        [Test]
        public void Compare_AggressiveWeights_PrefersFastPlan()
        {
            Assert.That(Scalarizer.Compare(PlanA, PlanB, Aggressive), Is.Positive);
        }

        /// <summary>Equal scalars compare equal.</summary>
        [Test]
        public void Compare_EqualScalars_ReturnsZero()
        {
            Assert.That(Scalarizer.Compare(Vector(1, 3), Vector(3, 1), Weights(1, 1)), Is.Zero);
        }

        /// <summary>A length mismatch throws.</summary>
        [Test]
        public void Compare_LengthMismatch_ThrowsArgumentException()
        {
            Assert.That(
                () => Scalarizer.Compare(Vector(1, 2, 3), Vector(1, 2, 3), Cautious),
                Throws.ArgumentException.With.Message.StartsWith("Cost and weights have different lengths: 3 and 2."));
        }

        /// <summary>A negative weighted step is not safe to prune on.</summary>
        [Test]
        public void IsPruningSafe_NegativeWeightedSum_ReturnsFalse()
        {
            Assert.That(Scalarizer.IsPruningSafe(Vector(-3, 1), Weights(1, 1)), Is.False);
        }

        /// <summary>A negative component with a non-negative weighted sum is safe.</summary>
        [Test]
        public void IsPruningSafe_NegativeComponentWithNonNegativeWeightedSum_ReturnsTrue()
        {
            Assert.That(Scalarizer.IsPruningSafe(Vector(-1, 2), Weights(0.5, 0.5)), Is.True);
        }
    }
}
