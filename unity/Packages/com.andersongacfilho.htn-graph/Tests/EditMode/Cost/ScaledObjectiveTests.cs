namespace HtnGraph.Tests.Cost
{
    using System;
    using HtnGraph.Cost;
    using NUnit.Framework;
    using static CostTestData;

    /// <summary>Tests of the fixed-scale wrapper.</summary>
    public class ScaledObjectiveTests
    {
        private static readonly DeltaObjective Distance = new DeltaObjective("distance", "travelled", 1);

        /// <summary>The inner cost is divided by the scale.</summary>
        [Test]
        public void Measure_ScaleFour_DividesInnerCost()
        {
            Assert.That(new ScaledObjective(Distance, 4).Measure(State(("travelled", 0)), State(("travelled", 2))), Is.EqualTo(0.5));
        }

        /// <summary>Zero is rejected.</summary>
        [Test]
        public void Constructor_ZeroScale_ThrowsArgumentOutOfRange()
        {
            Assert.That(
                () => new ScaledObjective(Distance, 0),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.StartsWith("Scale must be a finite positive number, got 0."));
        }

        /// <summary>A negative scale is rejected.</summary>
        [Test]
        public void Constructor_NegativeScale_ThrowsArgumentOutOfRange()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScaledObjective(Distance, -2));
        }

        /// <summary>NaN is rejected.</summary>
        [Test]
        public void Constructor_NaNScale_ThrowsArgumentOutOfRange()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScaledObjective(Distance, double.NaN));
        }

        /// <summary>An infinite scale is rejected.</summary>
        [Test]
        public void Constructor_InfiniteScale_ThrowsArgumentOutOfRange()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ScaledObjective(Distance, double.PositiveInfinity));
        }

        /// <summary>The wrapper keeps the inner name.</summary>
        [Test]
        public void Name_Wrapped_KeepsInnerName()
        {
            Assert.That(new ScaledObjective(Distance, 4).Name, Is.EqualTo("distance"));
        }
    }
}
