namespace HtnGraph.Tests.Cost
{
    using System;
    using HtnGraph.Cost;
    using NUnit.Framework;
    using static CostTestData;

    /// <summary>Tests of the ordered objective set.</summary>
    public class ObjectiveSetTests
    {
        /// <summary>An empty set is rejected.</summary>
        [Test]
        public void Constructor_Empty_ThrowsArgumentException()
        {
            Assert.That(
                () => new ObjectiveSet(new IObjective[0]),
                Throws.ArgumentException.With.Message.StartsWith("An objective set requires at least one objective."));
        }

        /// <summary>Repeated names are listed sorted.</summary>
        [Test]
        public void Constructor_RepeatedNames_MessageListsRepeatedNamesSorted()
        {
            Assert.That(
                () => new ObjectiveSet(new IObjective[]
                {
                    new DeltaObjective("time", "t", 1), new DeltaObjective("risk", "r", 1),
                    new DeltaObjective("time", "t2", 1), new DeltaObjective("risk", "r2", 1),
                }),
                Throws.ArgumentException.With.Message.StartsWith("Objective names must be unique; repeated: risk, time."));
        }

        /// <summary>Components follow the declaration order.</summary>
        [Test]
        public void Measure_TwoObjectives_ComponentsFollowDeclarationOrder()
        {
            var set = new ObjectiveSet(new IObjective[] { new DeltaObjective("time", "t", 1), new DeltaObjective("risk", "r", 10) });

            Assert.That(set.Measure(State(("t", 0), ("r", 0)), State(("t", 2), ("r", 1))).ToArray(), Is.EqualTo(new[] { 2.0, 10.0 }));
        }

        /// <summary>A key read by two objectives is listed once.</summary>
        [Test]
        public void Keys_SharedKey_ListedOnce()
        {
            var set = new ObjectiveSet(new IObjective[] { new DeltaObjective("a", "fuel", 1), new CounterObjective("b", "fuel", 1), new DeltaObjective("c", "time", 1) });

            Assert.That(set.Keys, Is.EqualTo(new[] { "fuel", "time" }));
        }

        /// <summary>An unknown name has index -1.</summary>
        [Test]
        public void IndexOf_UnknownName_ReturnsMinusOne()
        {
            Assert.That(new ObjectiveSet(new IObjective[] { new DeltaObjective("time", "t", 1) }).IndexOf("risk"), Is.EqualTo(-1));
        }
    }
}
