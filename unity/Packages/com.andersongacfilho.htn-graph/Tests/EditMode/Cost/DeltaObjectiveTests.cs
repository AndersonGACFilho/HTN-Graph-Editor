namespace HtnGraph.Tests.Cost
{
    using HtnGraph.Cost;
    using HtnGraph.World;
    using NUnit.Framework;
    using static CostTestData;

    /// <summary>Tests of the signed-change objective.</summary>
    public class DeltaObjectiveTests
    {
        private static readonly DeltaObjective AmmoSpent = new DeltaObjective("ammo spent", "Ammo", -1);

        /// <summary>The worked example: Ammo 10 to 9 costs 1.</summary>
        [Test]
        public void Measure_AmmoDropsByOneWithNegativeCostPerUnit_ReturnsOne()
        {
            Assert.That(AmmoSpent.Measure(State(("Ammo", 10)), State(("Ammo", 9))), Is.EqualTo(1.0));
        }

        /// <summary>A key missing before throws.</summary>
        [Test]
        public void Measure_KeyMissingBefore_ThrowsObjectiveEvaluationException()
        {
            Assert.That(
                () => AmmoSpent.Measure(new WorldState(), State(("Ammo", 9))),
                Throws.TypeOf<ObjectiveEvaluationException>().With.Message.EqualTo("Objective 'ammo spent' requires the missing fact 'Ammo'."));
        }

        /// <summary>A key missing after throws.</summary>
        [Test]
        public void Measure_KeyMissingAfter_ThrowsObjectiveEvaluationException()
        {
            Assert.That(
                () => AmmoSpent.Measure(State(("Ammo", 10)), new WorldState()),
                Throws.TypeOf<ObjectiveEvaluationException>().With.Property("Key").EqualTo("Ammo"));
        }

        /// <summary>A Bool value is not a number.</summary>
        [Test]
        public void Measure_BoolValue_ThrowsObjectiveEvaluationException()
        {
            Assert.That(
                () => AmmoSpent.Measure(State(("Ammo", true)), State(("Ammo", 9))),
                Throws.TypeOf<ObjectiveEvaluationException>().With.Message.EqualTo("Objective 'ammo spent' requires 'Ammo' to be numeric; got Bool."));
        }

        /// <summary>A String value is not a number.</summary>
        [Test]
        public void Measure_StringValue_ThrowsObjectiveEvaluationException()
        {
            Assert.Throws<ObjectiveEvaluationException>(() => AmmoSpent.Measure(State(("Ammo", 10)), State(("Ammo", "nine"))));
        }

        /// <summary>Int and Float values both read as double.</summary>
        [Test]
        public void Measure_IntAndFloatValues_ReadsBothAsDouble()
        {
            Assert.That(new DeltaObjective("x", "x", 1).Measure(State(("x", 3)), State(("x", 4.5))), Is.EqualTo(1.5));
        }

        /// <summary>No change gives +0.0, never -0.0.</summary>
        [Test]
        public void Measure_NoChangeWithNegativeCostPerUnit_ReturnsPositiveZero()
        {
            Assert.That(1.0 / AmmoSpent.Measure(State(("Ammo", 10)), State(("Ammo", 10))), Is.EqualTo(double.PositiveInfinity));
        }
    }
}
