namespace HtnGraph.Tests.Cost
{
    using System;
    using HtnGraph.Cost;
    using NUnit.Framework;
    using static ScalarizationTestData;

    /// <summary>Tests of the per-agent cost model.</summary>
    public class CostModelTests
    {
        private static readonly ObjectiveSet TimeAndRisk = new ObjectiveSet(new IObjective[]
        {
            new DeltaObjective("time", "elapsed", 1), new DeltaObjective("risk", "danger", 1),
        });

        /// <summary>Weights of another length are rejected at construction.</summary>
        [Test]
        public void Constructor_WeightsLengthMismatch_ThrowsArgumentException()
        {
            Assert.That(
                () => new CostModel(TimeAndRisk, new WeightedSumScalarizer(), new FixedPreference(PreferenceWeights.Uniform(3))),
                Throws.ArgumentException.With.Message.StartsWith("Preference has 3 weights but the objective set has 2 objectives."));
        }

        /// <summary>A preference change applies to the next comparison.</summary>
        [Test]
        public void Compare_PreferenceChangesWeights_UsesNewWeights()
        {
            var preference = new MutablePreference { Weights = Cautious };
            var model = new CostModel(TimeAndRisk, new WeightedSumScalarizer(), preference);
            var cautiousChoice = model.Compare(PlanA, PlanB);
            preference.Weights = Aggressive;

            Assert.That((Math.Sign(cautiousChoice), Math.Sign(model.Compare(PlanA, PlanB))), Is.EqualTo((-1, 1)));
        }

        /// <summary>A preference that changes length fails at the next call.</summary>
        [Test]
        public void Compare_PreferenceChangesLength_ThrowsInvalidOperationException()
        {
            var preference = new MutablePreference { Weights = Cautious };
            var model = new CostModel(TimeAndRisk, new WeightedSumScalarizer(), preference);
            preference.Weights = PreferenceWeights.Uniform(3);

            Assert.Throws<InvalidOperationException>(() => model.Compare(PlanA, PlanB));
        }

        /// <summary>The lexicographic order has no scalar value.</summary>
        [Test]
        public void TryScalarize_Lexicographic_ReturnsFalse()
        {
            var model = new CostModel(TimeAndRisk, new LexicographicScalarizer(), new FixedPreference(Cautious));

            Assert.That(model.TryScalarize(PlanA, out _), Is.False);
        }

        /// <summary>The weighted sum has a scalar value.</summary>
        [Test]
        public void TryScalarize_WeightedSum_ReturnsTrue()
        {
            var model = new CostModel(TimeAndRisk, new WeightedSumScalarizer(), new FixedPreference(Cautious));

            Assert.That(model.TryScalarize(PlanA, out var value) && Math.Abs(value - 1.6) < 1e-12, Is.True);
        }

        private sealed class MutablePreference : ICurrentPreference
        {
            public PreferenceWeights Weights { get; set; }
        }
    }
}
