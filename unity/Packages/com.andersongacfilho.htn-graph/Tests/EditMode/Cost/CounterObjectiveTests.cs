namespace HtnGraph.Tests.Cost
{
    using HtnGraph.Cost;
    using NUnit.Framework;
    using static CostTestData;

    /// <summary>Tests of the monotonic counter objective.</summary>
    public class CounterObjectiveTests
    {
        private static readonly CounterObjective FuelSpent = new CounterObjective("fuel spent", "fuel_used", 0.5);

        /// <summary>Growth of 2 costs twice the unit cost.</summary>
        [Test]
        public void Measure_CounterGrowsByTwo_ReturnsTwiceCostPerUnit()
        {
            Assert.That(FuelSpent.Measure(State(("fuel_used", 3)), State(("fuel_used", 5))), Is.EqualTo(1.0));
        }

        /// <summary>A decreasing counter throws.</summary>
        [Test]
        public void Measure_CounterDecreases_ThrowsObjectiveEvaluationException()
        {
            Assert.That(
                () => FuelSpent.Measure(State(("fuel_used", 5)), State(("fuel_used", 3))),
                Throws.TypeOf<ObjectiveEvaluationException>().With.Message.EqualTo(
                    "Cumulative fact 'fuel_used' decreased from 5 to 3; a cumulative counter must be monotonic."));
        }

        /// <summary>No growth gives +0.0.</summary>
        [Test]
        public void Measure_CounterUnchanged_ReturnsPositiveZero()
        {
            Assert.That(1.0 / new CounterObjective("ore", "ore", -1).Measure(State(("ore", 4)), State(("ore", 4))), Is.EqualTo(double.PositiveInfinity));
        }
    }
}
