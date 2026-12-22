namespace HtnGraph.Tests.World
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine.TestTools.Constraints;
    using Is = UnityEngine.TestTools.Constraints.Is;

    /// <summary>Tests of WorldValue.Compare against the spec's check_condition.</summary>
    public class WorldValueCompareTests
    {
        /// <summary>Equal booleans are equal.</summary>
        [Test]
        public void Equal_SameBools_IsTrue()
        {
            Assert.That(Compare(true, ConditionOperator.Equal, true), Is.True);
        }

        /// <summary>A Bool never equals a number.</summary>
        [Test]
        public void Equal_BoolAndOne_IsFalse()
        {
            Assert.That(Compare(true, ConditionOperator.Equal, 1), Is.False);
        }

        /// <summary>1 equals 1.0.</summary>
        [Test]
        public void Equal_IntAndEqualFloat_IsTrue()
        {
            Assert.That(Compare(1, ConditionOperator.Equal, 1.0), Is.True);
        }

        /// <summary>2^53 + 1 is not 2^53 as a double, even though converting would round to it.</summary>
        [Test]
        public void Equal_LargeIntAndNearestFloat_IsFalse()
        {
            Assert.That(Compare(9007199254740993L, ConditionOperator.Equal, 9007199254740992.0), Is.False);
        }

        /// <summary>A String never equals an Int.</summary>
        [Test]
        public void Equal_StringAndInt_IsFalse()
        {
            Assert.That(Compare("1", ConditionOperator.Equal, 1), Is.False);
        }

        /// <summary>Equal strings are equal.</summary>
        [Test]
        public void Equal_SameStrings_IsTrue()
        {
            Assert.That(Compare("key", ConditionOperator.Equal, "key"), Is.True);
        }

        /// <summary>NaN equals nothing, itself included.</summary>
        [Test]
        public void Equal_NaNAndNaN_IsFalse()
        {
            Assert.That(Compare(double.NaN, ConditionOperator.Equal, double.NaN), Is.False);
        }

        /// <summary>NotEqual is the negation of Equal, so NaN != NaN.</summary>
        [Test]
        public void NotEqual_NaNAndNaN_IsTrue()
        {
            Assert.That(Compare(double.NaN, ConditionOperator.NotEqual, double.NaN), Is.True);
        }

        /// <summary>3 &gt; 2.5.</summary>
        [Test]
        public void Greater_IntAndSmallerFloat_IsTrue()
        {
            Assert.That(Compare(3, ConditionOperator.Greater, 2.5), Is.True);
        }

        /// <summary>Any Int is less than +infinity.</summary>
        [Test]
        public void Less_IntAndPositiveInfinity_IsTrue()
        {
            Assert.That(Compare(long.MaxValue, ConditionOperator.Less, double.PositiveInfinity), Is.True);
        }

        /// <summary>Any Int is greater than -infinity.</summary>
        [Test]
        public void Greater_IntAndNegativeInfinity_IsTrue()
        {
            Assert.That(Compare(long.MinValue, ConditionOperator.Greater, double.NegativeInfinity), Is.True);
        }

        /// <summary>2 &gt;= 2.0.</summary>
        [Test]
        public void GreaterOrEqual_IntAndEqualFloat_IsTrue()
        {
            Assert.That(Compare(2, ConditionOperator.GreaterOrEqual, 2.0), Is.True);
        }

        /// <summary>Any ordering with NaN is false.</summary>
        [Test]
        public void LessOrEqual_FloatAndNaN_IsFalse()
        {
            Assert.That(Compare(1.0, ConditionOperator.LessOrEqual, double.NaN), Is.False);
        }

        /// <summary>Ordering a Bool fails.</summary>
        [Test]
        public void Greater_BoolOperand_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => Compare(true, ConditionOperator.Greater, 1));
        }

        /// <summary>Ordering a String fails.</summary>
        [Test]
        public void Less_StringOperand_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => Compare("a", ConditionOperator.Less, 1));
        }

        /// <summary>The ordering error names the operator and both kinds.</summary>
        [Test]
        public void Greater_BoolOperand_MessageNamesOperatorAndKinds()
        {
            Assert.That(
                () => Compare(true, ConditionOperator.Greater, 1),
                Throws.TypeOf<WorldValueException>().With.Message
                    .EqualTo("Operator '>' requires numeric values. Got Bool and Int."));
        }

        /// <summary>An operator outside the enum fails.</summary>
        [Test]
        public void Compare_UndefinedOperator_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Compare(1, (ConditionOperator)99, 1));
        }

        /// <summary>Comparing numbers allocates no managed memory.</summary>
        [Test]
        public void Compare_Numbers_DoesNotAllocate()
        {
            var integer = WorldValue.FromInt(3);
            var real = WorldValue.FromFloat(2.5);
            CompareAll(integer, real);

            Assert.That(() => CompareAll(integer, real), Is.Not.AllocatingGCMemory());
        }

        private static bool Compare(WorldValue current, ConditionOperator op, WorldValue expected)
        {
            return WorldValue.Compare(current, op, expected);
        }

        private static void CompareAll(WorldValue integer, WorldValue real)
        {
            WorldValue.Compare(integer, ConditionOperator.Equal, real);
            WorldValue.Compare(integer, ConditionOperator.NotEqual, integer);
            WorldValue.Compare(integer, ConditionOperator.Greater, real);
            WorldValue.Compare(real, ConditionOperator.Less, integer);
            WorldValue.Compare(real, ConditionOperator.GreaterOrEqual, real);
            WorldValue.Compare(integer, ConditionOperator.LessOrEqual, integer);
        }
    }
}
