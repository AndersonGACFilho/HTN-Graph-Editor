namespace HtnGraph.Tests.Cost
{
    using System;
    using HtnGraph.Cost;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.World;
    using NUnit.Framework;
    using static CostTestData;

    /// <summary>Tests of the plan cost replay.</summary>
    public class PlanCostCalculatorTests
    {
        private static readonly ObjectiveSet Objectives = new ObjectiveSet(new IObjective[] { new DeltaObjective("ammo", "Ammo", 1) });
        private static readonly PrimitiveTask Restock = Primitive("restock", EffectType.PlanOnly, new Effect("Ammo", EffectOperator.Add, 5));
        private static readonly PrimitiveTask Double = Primitive("double", EffectType.PlanOnly, new Effect("Ammo", EffectOperator.Multiply, 2));

        /// <summary>The second task is measured on the state the first produced.</summary>
        [Test]
        public void Calculate_SecondTaskDependsOnFirstEffect_MeasuredOnUpdatedState()
        {
            var cost = new PlanCostCalculator(Objectives).Calculate(new[] { Restock, Double }, State(("Ammo", 10)));

            Assert.That(cost.PerTask[1][0], Is.EqualTo(15.0));
        }

        /// <summary>An empty plan costs the zero vector.</summary>
        [Test]
        public void Calculate_EmptyPlan_TotalIsZero()
        {
            Assert.That(new PlanCostCalculator(Objectives).Calculate(new PrimitiveTask[0], State(("Ammo", 10))).Total, Is.EqualTo(CostVector.Zero(1)));
        }

        /// <summary>The initial state is never modified.</summary>
        [Test]
        public void Calculate_AfterCall_InitialStateUnchanged()
        {
            var initial = State(("Ammo", 10));
            new PlanCostCalculator(Objectives).Calculate(new[] { Restock, Double }, initial);

            Assert.That(initial["Ammo"], Is.EqualTo(WorldValue.FromInt(10)));
        }

        /// <summary>A method without subtasks costs nothing.</summary>
        [Test]
        public void ForDecomposition_EmptyMethod_ReturnsZero()
        {
            var cost = new PlanCostCalculator(Objectives).Calculate(new[] { Restock, Double }, State(("Ammo", 10)));

            Assert.That(cost.ForDecomposition(Record(1, 1)), Is.EqualTo(CostVector.Zero(1)));
        }

        /// <summary>An outer method costs its nested slice plus its own direct primitives.</summary>
        [Test]
        public void ForDecomposition_OuterMethod_IncludesNestedSlices()
        {
            var cost = new PlanCostCalculator(Objectives).Calculate(new[] { Restock, Double, Restock }, State(("Ammo", 10)));

            Assert.That(cost.ForDecomposition(Record(0, 3)), Is.EqualTo(cost.ForDecomposition(Record(0, 2)).Add(cost.PerTask[2])));
        }

        /// <summary>A slice whose start is after its end is rejected.</summary>
        [Test]
        public void ForSlice_StartAfterEnd_ThrowsArgumentOutOfRange()
        {
            var cost = new PlanCostCalculator(Objectives).Calculate(new[] { Restock, Double }, State(("Ammo", 10)));

            Assert.Throws<ArgumentOutOfRangeException>(() => cost.ForSlice(2, 1));
        }
    }
}
