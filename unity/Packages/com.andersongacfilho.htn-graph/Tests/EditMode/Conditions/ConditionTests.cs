namespace HtnGraph.Tests.Conditions
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of a single condition: evaluation, validation, equality and text.</summary>
    public class ConditionTests
    {
        /// <summary>A missing key fails the condition without an exception.</summary>
        [Test]
        public void IsSatisfied_MissingKey_ReturnsFalse()
        {
            var condition = new Condition("Ammo", ConditionOperator.Greater, 0);

            Assert.That(condition.IsSatisfied(new WorldState()), Is.False);
        }

        /// <summary>A present key with the expected value satisfies "=".</summary>
        [Test]
        public void IsSatisfied_EqualValue_ReturnsTrue()
        {
            var condition = new Condition("HasA", ConditionOperator.Equal, true);

            Assert.That(condition.IsSatisfied(State("HasA", true)), Is.True);
        }

        /// <summary>A Bool key never equals 1.</summary>
        [Test]
        public void IsSatisfied_BoolKeyComparedWithOne_ReturnsFalse()
        {
            var condition = new Condition("Flag", ConditionOperator.Equal, 1);

            Assert.That(condition.IsSatisfied(State("Flag", true)), Is.False);
        }

        /// <summary>Ordering a key that holds a Bool fails.</summary>
        [Test]
        public void IsSatisfied_GreaterOnBoolKey_ThrowsWorldValueException()
        {
            var condition = new Condition("Flag", ConditionOperator.Greater, 0);

            Assert.Throws<WorldValueException>(() => condition.IsSatisfied(State("Flag", true)));
        }

        /// <summary>The evaluation error names the condition.</summary>
        [Test]
        public void IsSatisfied_GreaterOnBoolKey_MessageNamesCondition()
        {
            var condition = new Condition("Flag", ConditionOperator.Greater, 0);

            Assert.That(
                () => condition.IsSatisfied(State("Flag", true)),
                Throws.TypeOf<WorldValueException>().With.Message.StartsWith("Condition 'Flag > 0': "));
        }

        /// <summary>A null key is rejected.</summary>
        [Test]
        public void Constructor_NullKey_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new Condition(null, ConditionOperator.Equal, 1));
        }

        /// <summary>An operator outside the enum is rejected.</summary>
        [Test]
        public void Constructor_UndefinedOperator_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Condition("a", (ConditionOperator)99, 1));
        }

        /// <summary>An ordering operator with a String expected value is rejected at construction.</summary>
        [Test]
        public void Constructor_GreaterWithStringExpected_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => new Condition("a", ConditionOperator.Greater, "x"));
        }

        /// <summary>"=" accepts a String expected value.</summary>
        [Test]
        public void Constructor_EqualWithStringExpected_IsAllowed()
        {
            Assert.DoesNotThrow(() => new Condition("Name", ConditionOperator.Equal, "Bob"));
        }

        /// <summary>Same key, operator and value are equal.</summary>
        [Test]
        public void Equals_SameKeyOperatorValue_IsTrue()
        {
            var first = new Condition("a", ConditionOperator.Less, 3);
            var second = new Condition("a", ConditionOperator.Less, 3);

            Assert.That(first.Equals(second), Is.True);
        }

        /// <summary>Equality is strict: 1 and 1.0 differ.</summary>
        [Test]
        public void Equals_IntAndFloatExpected_IsFalse()
        {
            var first = new Condition("a", ConditionOperator.Equal, 1);
            var second = new Condition("a", ConditionOperator.Equal, 1.0);

            Assert.That(first.Equals(second), Is.False);
        }

        /// <summary>String values are quoted.</summary>
        [Test]
        public void ToString_StringExpected_QuotesValue()
        {
            Assert.That(new Condition("Name", ConditionOperator.Equal, "Bob").ToString(), Is.EqualTo("Name = \"Bob\""));
        }

        /// <summary>LessOrEqual prints the spec symbol.</summary>
        [Test]
        public void ToString_LessOrEqual_UsesSpecSymbol()
        {
            Assert.That(new Condition("Speed", ConditionOperator.LessOrEqual, 2.5).ToString(), Is.EqualTo("Speed <= 2.5"));
        }

        private static WorldState State(string key, WorldValue value)
        {
            var state = new WorldState();
            state.Set(key, value);
            return state;
        }
    }
}
