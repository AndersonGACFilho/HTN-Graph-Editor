namespace HtnGraph.Tests.Effects
{
    using System;
    using HtnGraph.Effects;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of named effect sets: order, atomicity, trials, type and equality.</summary>
    public class EffectSetTests
    {
        /// <summary>Effects apply in declaration order.</summary>
        [Test]
        public void Apply_TwoEffects_AppliesInOrder()
        {
            var state = new WorldState();
            EffectSet.Named("s", EffectType.PlanOnly, e => e.Set("a", 1).Set("b", 2)).Apply(state);

            Assert.That(state.ToString(), Is.EqualTo("WorldState(a: 1, b: 2)"));
        }

        /// <summary>Effects on the same key apply in sequence: {x: 1}, + 1, * 2 gives 4.</summary>
        [Test]
        public void Apply_TwoEffectsOnSameKey_AppliesSequentially()
        {
            var state = State("x", 1);
            EffectSet.Named("s", EffectType.PlanOnly, e => e.Add("x", 1).Multiply("x", 2)).Apply(state);

            Assert.That(state["x"], Is.EqualTo(WorldValue.FromInt(4)));
        }

        /// <summary>A set is not atomic: the first write stays when the second effect fails.</summary>
        [Test]
        public void Apply_SecondEffectThrows_KeepsFirstWrite()
        {
            var state = new WorldState();
            var set = EffectSet.Named("s", EffectType.PlanOnly, e => e.Set("a", 1).Add("missing", 1));
            try
            {
                set.Apply(state);
            }
            catch (MissingWorldKeyException)
            {
            }

            Assert.That(state.ContainsKey("a"), Is.True);
        }

        /// <summary>A set applied inside a rolled-back trial leaves no trace.</summary>
        [Test]
        public void Apply_InsideRolledBackTrial_RestoresState()
        {
            var state = State("x", 1);
            using (state.BeginTrial())
            {
                EffectSet.Named("s", EffectType.PlanOnly, e => e.Add("x", 1).Set("y", true)).Apply(state);
            }

            Assert.That(state.ToString(), Is.EqualTo("WorldState(x: 1)"));
        }

        /// <summary>A blank name is rejected.</summary>
        [Test]
        public void Constructor_BlankName_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new EffectSet(" ", EffectType.PlanOnly));
        }

        /// <summary>A set may have no effects.</summary>
        [Test]
        public void Constructor_NoEffects_IsAllowed()
        {
            Assert.That(new EffectSet("Nothing", EffectType.PlanOnly).Effects, Is.Empty);
        }

        /// <summary>PlanOnly does not apply at execution.</summary>
        [Test]
        public void AppliesAtExecution_PlanOnly_IsFalse()
        {
            Assert.That(new EffectSet("s", EffectType.PlanOnly).AppliesAtExecution, Is.False);
        }

        /// <summary>PlanAndExecute applies at execution.</summary>
        [Test]
        public void AppliesAtExecution_PlanAndExecute_IsTrue()
        {
            Assert.That(new EffectSet("s", EffectType.PlanAndExecute).AppliesAtExecution, Is.True);
        }

        /// <summary>The builder form keeps the order of its calls.</summary>
        [Test]
        public void Named_TwoBuilderCalls_CreatesEffectsInOrder()
        {
            var set = EffectSet.Named("Shoot", EffectType.PlanAndExecute, e => e.Add("Ammo", -1).Not("WeaponReady"));
            var expected = new[]
            {
                new Effect("Ammo", EffectOperator.Add, -1),
                new Effect("WeaponReady", EffectOperator.Not),
            };

            Assert.That(set.Effects, Is.EqualTo(expected));
        }

        /// <summary>A null definition is rejected.</summary>
        [Test]
        public void Named_NullDefine_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => EffectSet.Named("s", EffectType.PlanOnly, null));
        }

        /// <summary>The type is part of equality.</summary>
        [Test]
        public void Equals_SameNameDifferentType_IsFalse()
        {
            Assert.That(new EffectSet("s", EffectType.PlanOnly).Equals(new EffectSet("s", EffectType.PlanAndExecute)), Is.False);
        }

        private static WorldState State(string key, WorldValue value)
        {
            var state = new WorldState();
            state.Set(key, value);
            return state;
        }
    }
}
