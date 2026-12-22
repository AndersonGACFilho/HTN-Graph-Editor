namespace HtnGraph.Tests.Cost
{
    using System;
    using HtnGraph.Cost;
    using NUnit.Framework;

    /// <summary>Tests of normalized preference weights.</summary>
    public class PreferenceWeightsTests
    {
        /// <summary>[1, 3] normalizes to [0.25, 0.75].</summary>
        [Test]
        public void Normalize_OneAndThree_ReturnsQuarterAndThreeQuarters()
        {
            Assert.That(PreferenceWeights.Normalize(new[] { 1.0, 3.0 }).ToArray(), Is.EqualTo(new[] { 0.25, 0.75 }));
        }

        /// <summary>An empty list is rejected.</summary>
        [Test]
        public void Normalize_Empty_ThrowsArgumentException()
        {
            Assert.That(
                () => PreferenceWeights.Normalize(new double[0]),
                Throws.ArgumentException.With.Message.StartsWith("Preference weights require at least one component."));
        }

        /// <summary>A negative value is rejected.</summary>
        [Test]
        public void Normalize_NegativeValue_ThrowsArgumentException()
        {
            Assert.That(
                () => PreferenceWeights.Normalize(new[] { 1.0, -1.0 }),
                Throws.ArgumentException.With.Message.StartsWith("Preference weight 1 must be finite and non-negative, got -1."));
        }

        /// <summary>NaN is rejected.</summary>
        [Test]
        public void Normalize_NaN_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => PreferenceWeights.Normalize(new[] { double.NaN }));
        }

        /// <summary>Infinity is rejected.</summary>
        [Test]
        public void Normalize_Infinity_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => PreferenceWeights.Normalize(new[] { double.PositiveInfinity, 1.0 }));
        }

        /// <summary>All zeros are rejected.</summary>
        [Test]
        public void Normalize_AllZero_ThrowsArgumentException()
        {
            Assert.That(
                () => PreferenceWeights.Normalize(new[] { 0.0, 0.0 }),
                Throws.ArgumentException.With.Message.StartsWith("Preference weights must not all be zero."));
        }

        /// <summary>Uniform weights give 1/n each.</summary>
        [Test]
        public void Uniform_Four_EachComponentIsQuarter()
        {
            Assert.That(PreferenceWeights.Uniform(4).ToArray(), Is.EqualTo(new[] { 0.25, 0.25, 0.25, 0.25 }));
        }

        /// <summary>Weights are values.</summary>
        [Test]
        public void Equals_SameComponents_ReturnsTrue()
        {
            Assert.That(PreferenceWeights.Normalize(new[] { 1.0, 3.0 }), Is.EqualTo(PreferenceWeights.Normalize(new[] { 2.0, 6.0 })));
        }
    }
}
