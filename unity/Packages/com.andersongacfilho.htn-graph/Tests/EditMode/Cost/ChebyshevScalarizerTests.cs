namespace HtnGraph.Tests.Cost
{
    using HtnGraph.Cost;
    using NUnit.Framework;
    using static ScalarizationTestData;

    /// <summary>Tests of the Chebyshev scalarizer.</summary>
    public class ChebyshevScalarizerTests
    {
        private static readonly ChebyshevScalarizer Scalarizer = new ChebyshevScalarizer();

        /// <summary>Cautious weights prefer the low-risk plan A (0.8 against 2.4).</summary>
        [Test]
        public void Compare_CautiousWeights_PrefersLowRiskPlan()
        {
            Assert.That(Scalarizer.Compare(PlanA, PlanB, Cautious), Is.Negative);
        }

        /// <summary>Aggressive weights prefer the fast plan B (1.6 against 3.2).</summary>
        [Test]
        public void Compare_AggressiveWeights_PrefersFastPlan()
        {
            Assert.That(Scalarizer.Compare(PlanA, PlanB, Aggressive), Is.Positive);
        }

        /// <summary>An objective with weight 0 cannot win the maximum.</summary>
        [Test]
        public void Scalarize_ZeroWeightObjective_IsIgnored()
        {
            Assert.That(Scalarizer.Scalarize(Vector(-2, 100), Weights(1, 0)), Is.EqualTo(-2.0));
        }

        /// <summary>A reference point is subtracted before weighting.</summary>
        [Test]
        public void Scalarize_WithReference_SubtractsReference()
        {
            Assert.That(new ChebyshevScalarizer(Vector(1, 1)).Scalarize(Vector(5, 3), Weights(1, 1)), Is.EqualTo(2.0));
        }

        /// <summary>A gain on a weighted objective makes pruning unsafe.</summary>
        [Test]
        public void IsPruningSafe_NegativeComponentWithPositiveWeight_ReturnsFalse()
        {
            Assert.That(Scalarizer.IsPruningSafe(Vector(-1, 5), Weights(1, 1)), Is.False);
        }
    }
}
