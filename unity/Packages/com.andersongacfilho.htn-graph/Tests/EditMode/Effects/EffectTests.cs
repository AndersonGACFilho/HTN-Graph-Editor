namespace HtnGraph.Tests.Effects
{
    using System;
    using HtnGraph.Effects;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine.TestTools.Constraints;
    using Is = UnityEngine.TestTools.Constraints.Is;

    /// <summary>Tests of a single effect: application, Default, validation, equality and text.</summary>
    public class EffectTests
    {
        /// <summary>Set writes a missing key without a Default.</summary>
        [Test]
        public void Apply_SetOnMissingKey_WritesValue()
        {
            var state = new WorldState();
            new Effect("HasC", EffectOperator.Set, true).Apply(state);

            Assert.That(state["HasC"], Is.EqualTo(WorldValue.FromBool(true)));
        }

        /// <summary>Set overwrites an existing key.</summary>
        [Test]
        public void Apply_SetOnExistingKey_Overwrites()
        {
            var state = State("HasC", false);
            new Effect("HasC", EffectOperator.Set, true).Apply(state);

            Assert.That(state["HasC"], Is.EqualTo(WorldValue.FromBool(true)));
        }

        /// <summary>Add adds the operand to the current value.</summary>
        [Test]
        public void Apply_AddOnExistingKey_AddsOperand()
        {
            var state = State("Ammo", 3);
            new Effect("Ammo", EffectOperator.Add, 2).Apply(state);

            Assert.That(state["Ammo"], Is.EqualTo(WorldValue.FromInt(5)));
        }

        /// <summary>A missing key starts from the Default: {} with Ammo - 1 (default 10) gives 9.</summary>
        [Test]
        public void Apply_AddOnMissingKeyWithDefault_StartsFromDefault()
        {
            var state = new WorldState();
            new Effect("Ammo", EffectOperator.Add, -1, 10).Apply(state);

            Assert.That(state["Ammo"], Is.EqualTo(WorldValue.FromInt(9)));
        }

        /// <summary>A present key wins over the Default: {Ammo: 3} gives 2.</summary>
        [Test]
        public void Apply_AddOnExistingKeyWithDefault_IgnoresDefault()
        {
            var state = State("Ammo", 3);
            new Effect("Ammo", EffectOperator.Add, -1, 10).Apply(state);

            Assert.That(state["Ammo"], Is.EqualTo(WorldValue.FromInt(2)));
        }

        /// <summary>Without a Default, a missing key fails as in the spec.</summary>
        [Test]
        public void Apply_AddOnMissingKeyWithoutDefault_ThrowsMissingWorldKeyException()
        {
            Assert.Throws<MissingWorldKeyException>(() => new Effect("Ammo", EffectOperator.Add, -1).Apply(new WorldState()));
        }

        /// <summary>The missing-key error names the key.</summary>
        [Test]
        public void Apply_MissingKeyWithoutDefault_ExceptionNamesKey()
        {
            Assert.That(
                () => new Effect("Ammo", EffectOperator.Add, -1).Apply(new WorldState()),
                Throws.TypeOf<MissingWorldKeyException>().With.Property("Key").EqualTo("Ammo"));
        }

        /// <summary>not on a missing key negates the Default.</summary>
        [Test]
        public void Apply_NotOnMissingKeyWithDefault_NegatesDefault()
        {
            var state = new WorldState();
            new Effect("WeaponReady", EffectOperator.Not, default, true).Apply(state);

            Assert.That(state["WeaponReady"], Is.EqualTo(WorldValue.FromBool(false)));
        }

        /// <summary>not on a missing key without a Default fails.</summary>
        [Test]
        public void Apply_NotOnMissingKeyWithoutDefault_ThrowsMissingWorldKeyException()
        {
            Assert.Throws<MissingWorldKeyException>(() => new Effect("WeaponReady", EffectOperator.Not).Apply(new WorldState()));
        }

        /// <summary>not true writes false.</summary>
        [Test]
        public void Apply_NotOnTrue_WritesFalse()
        {
            var state = State("WeaponReady", true);
            new Effect("WeaponReady", EffectOperator.Not).Apply(state);

            Assert.That(state["WeaponReady"], Is.EqualTo(WorldValue.FromBool(false)));
        }

        /// <summary>Adding to a Bool fails.</summary>
        [Test]
        public void Apply_AddOnBoolKey_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => new Effect("Ammo", EffectOperator.Add, 1).Apply(State("Ammo", true)));
        }

        /// <summary>A failing effect writes nothing.</summary>
        [Test]
        public void Apply_AddOnBoolKey_LeavesStateUnchanged()
        {
            var state = State("Ammo", true);
            try
            {
                new Effect("Ammo", EffectOperator.Add, 1).Apply(state);
            }
            catch (WorldValueException)
            {
            }

            Assert.That(state["Ammo"], Is.EqualTo(WorldValue.FromBool(true)));
        }

        /// <summary>Floor division follows Python: -7 // 2 is -4.</summary>
        [Test]
        public void Apply_FloorDivideOnNegativeKey_UsesFloorSemantics()
        {
            var state = State("x", -7);
            new Effect("x", EffectOperator.FloorDivide, 2).Apply(state);

            Assert.That(state["x"], Is.EqualTo(WorldValue.FromInt(-4)));
        }

        /// <summary>Set does not take a Default.</summary>
        [Test]
        public void Constructor_SetWithDefault_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new Effect("a", EffectOperator.Set, 1, 2));
        }

        /// <summary>Arithmetic needs a numeric operand.</summary>
        [Test]
        public void Constructor_AddWithStringValue_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => new Effect("a", EffectOperator.Add, "1"));
        }

        /// <summary>Arithmetic needs a numeric Default.</summary>
        [Test]
        public void Constructor_AddWithBoolDefault_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => new Effect("a", EffectOperator.Add, 1, true));
        }

        /// <summary>not needs a Bool Default.</summary>
        [Test]
        public void Constructor_NotWithIntDefault_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => new Effect("a", EffectOperator.Not, default, 1));
        }

        /// <summary>Dividing by a constant zero is rejected at construction.</summary>
        [Test]
        public void Constructor_DivideByZeroValue_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new Effect("a", EffectOperator.Divide, 0));
        }

        /// <summary>A null key is rejected.</summary>
        [Test]
        public void Constructor_NullKey_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new Effect(null, EffectOperator.Set, 1));
        }

        /// <summary>Effects differing only by Default are different.</summary>
        [Test]
        public void Equals_SameFieldsDifferentDefault_IsFalse()
        {
            var first = new Effect("Ammo", EffectOperator.Add, -1, 10);
            var second = new Effect("Ammo", EffectOperator.Add, -1, 5);

            Assert.That(first.Equals(second), Is.False);
        }

        /// <summary>The text shows the Default.</summary>
        [Test]
        public void ToString_AddWithDefault_ShowsDefault()
        {
            Assert.That(new Effect("Ammo", EffectOperator.Subtract, 1, 10).ToString(), Is.EqualTo("Ammo - 1 (default 10)"));
        }

        /// <summary>not prints as a prefix.</summary>
        [Test]
        public void ToString_Not_ShowsNotPrefix()
        {
            Assert.That(new Effect("WeaponReady", EffectOperator.Not).ToString(), Is.EqualTo("not WeaponReady"));
        }

        /// <summary>Applying to an existing Int key allocates nothing.</summary>
        [Test]
        public void Apply_ExistingIntKey_DoesNotAllocate()
        {
            var effect = new Effect("Ammo", EffectOperator.Add, 1);
            var state = State("Ammo", 3);
            effect.Apply(state);

            Assert.That(() => { effect.Apply(state); }, Is.Not.AllocatingGCMemory());
        }

        private static WorldState State(string key, WorldValue value)
        {
            var state = new WorldState();
            state.Set(key, value);
            return state;
        }
    }
}
