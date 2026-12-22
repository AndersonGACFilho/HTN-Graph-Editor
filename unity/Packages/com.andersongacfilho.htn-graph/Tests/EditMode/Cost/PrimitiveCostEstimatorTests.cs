namespace HtnGraph.Tests.Cost
{
    using HtnGraph;
    using HtnGraph.Cost;
    using HtnGraph.Effects;
    using HtnGraph.World;
    using NUnit.Framework;
    using static CostTestData;

    /// <summary>Tests of the per-primitive cost prediction.</summary>
    public class PrimitiveCostEstimatorTests
    {
        private static readonly ObjectiveSet Objectives = new ObjectiveSet(new IObjective[] { new DeltaObjective("ammo spent", "Ammo", -1) });

        /// <summary>A shot spends one bullet.</summary>
        [Test]
        public void Estimate_ShootEffect_ReturnsAmmoSpent()
        {
            var shoot = Primitive("shoot", EffectType.PlanAndExecute, new Effect("Ammo", EffectOperator.Subtract, 1));

            Assert.That(new PrimitiveCostEstimator(Objectives).Estimate(shoot, State(("Ammo", 10)))[0], Is.EqualTo(1.0));
        }

        /// <summary>Estimating leaves the state as it was.</summary>
        [Test]
        public void Estimate_AfterCall_StateUnchanged()
        {
            var state = State(("Ammo", 10));
            new PrimitiveCostEstimator(Objectives).Estimate(Primitive("shoot", EffectType.PlanAndExecute, new Effect("Ammo", EffectOperator.Subtract, 1)), state);

            Assert.That(state["Ammo"], Is.EqualTo(WorldValue.FromInt(10)));
        }

        /// <summary>An effect that throws still leaves the state as it was.</summary>
        [Test]
        public void Estimate_EffectThrows_StateUnchanged()
        {
            var state = State(("Ammo", 10));
            var broken = Primitive("broken", EffectType.PlanAndExecute, new Effect("Ammo", EffectOperator.Subtract, 1), new Effect("fuel", EffectOperator.Subtract, 1));
            try
            {
                new PrimitiveCostEstimator(Objectives).Estimate(broken, state);
            }
            catch (MissingWorldKeyException)
            {
            }

            Assert.That(state["Ammo"], Is.EqualTo(WorldValue.FromInt(10)));
        }

        /// <summary>PlanOnly effects count, because planning simulates them.</summary>
        [Test]
        public void Estimate_PlanOnlyEffect_IsCounted()
        {
            var aim = Primitive("aim", EffectType.PlanOnly, new Effect("Ammo", EffectOperator.Subtract, 2));

            Assert.That(new PrimitiveCostEstimator(Objectives).Estimate(aim, State(("Ammo", 10)))[0], Is.EqualTo(2.0));
        }

        /// <summary>ApplyAndMeasure keeps the effects.</summary>
        [Test]
        public void ApplyAndMeasure_AfterCall_EffectsKept()
        {
            var state = State(("Ammo", 10));
            new PrimitiveCostEstimator(Objectives).ApplyAndMeasure(Primitive("shoot", EffectType.PlanAndExecute, new Effect("Ammo", EffectOperator.Subtract, 1)), state);

            Assert.That(state["Ammo"], Is.EqualTo(WorldValue.FromInt(9)));
        }
    }
}
