namespace HtnGraph.Tests.World
{
    using System;
    using HtnGraph.Effects;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine.TestTools.Constraints;
    using Is = UnityEngine.TestTools.Constraints.Is;

    /// <summary>Tests of WorldValue.Apply against the spec's apply_effect.</summary>
    public class WorldValueApplyTests
    {
        /// <summary>Set returns the operand whatever the current value.</summary>
        [Test]
        public void Set_AnyCurrent_ReturnsOperand()
        {
            Assert.That(Apply(5, EffectOperator.Set, "text"), Is.EqualTo(WorldValue.FromString("text")));
        }

        /// <summary>not true is false.</summary>
        [Test]
        public void Not_True_ReturnsFalse()
        {
            Assert.That(Apply(true, EffectOperator.Not, false), Is.EqualTo(WorldValue.FromBool(false)));
        }

        /// <summary>not needs a Bool.</summary>
        [Test]
        public void Not_IntCurrent_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => Apply(1, EffectOperator.Not, false));
        }

        /// <summary>2 + 3 is the Int 5.</summary>
        [Test]
        public void Add_TwoInts_ReturnsInt()
        {
            Assert.That(Apply(2, EffectOperator.Add, 3), Is.EqualTo(WorldValue.FromInt(5)));
        }

        /// <summary>2 + 0.5 is the Float 2.5.</summary>
        [Test]
        public void Add_IntAndFloat_ReturnsFloat()
        {
            Assert.That(Apply(2, EffectOperator.Add, 0.5), Is.EqualTo(WorldValue.FromFloat(2.5)));
        }

        /// <summary>Int addition past 64 bits overflows.</summary>
        [Test]
        public void Add_IntOverflow_ThrowsOverflowException()
        {
            Assert.Throws<OverflowException>(() => Apply(long.MaxValue, EffectOperator.Add, 1));
        }

        /// <summary>Arithmetic rejects a Bool.</summary>
        [Test]
        public void Add_BoolOperand_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => Apply(1, EffectOperator.Add, true));
        }

        /// <summary>Arithmetic rejects a String.</summary>
        [Test]
        public void Add_StringOperand_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => Apply(1, EffectOperator.Add, "1"));
        }

        /// <summary>Float multiplication follows IEEE: 1e308 * 10 is +infinity.</summary>
        [Test]
        public void Multiply_LargeFloats_ReturnsPositiveInfinity()
        {
            Assert.That(
                Apply(1e308, EffectOperator.Multiply, 10.0),
                Is.EqualTo(WorldValue.FromFloat(double.PositiveInfinity)));
        }

        /// <summary>7 / 2 is 3.5.</summary>
        [Test]
        public void Divide_TwoInts_ReturnsFloat()
        {
            Assert.That(Apply(7, EffectOperator.Divide, 2), Is.EqualTo(WorldValue.FromFloat(3.5)));
        }

        /// <summary>4 / 2 is the Float 2.0.</summary>
        [Test]
        public void Divide_EvenInts_ReturnsFloatKind()
        {
            Assert.That(Apply(4, EffectOperator.Divide, 2).Kind, Is.EqualTo(WorldValueKind.Float));
        }

        /// <summary>Division by the Int 0 fails.</summary>
        [Test]
        public void Divide_ByIntZero_ThrowsDivideByZeroException()
        {
            Assert.Throws<DivideByZeroException>(() => Apply(1, EffectOperator.Divide, 0));
        }

        /// <summary>Division by -0.0 fails.</summary>
        [Test]
        public void Divide_ByNegativeFloatZero_ThrowsDivideByZeroException()
        {
            Assert.Throws<DivideByZeroException>(() => Apply(1.0, EffectOperator.Divide, -0.0));
        }

        /// <summary>The kind check comes before the zero check.</summary>
        [Test]
        public void Divide_BoolByZero_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => Apply(true, EffectOperator.Divide, 0));
        }

        /// <summary>-7 % 3 is 2.</summary>
        [Test]
        public void Modulo_NegativeIntDividend_TakesDivisorSign()
        {
            Assert.That(Apply(-7, EffectOperator.Modulo, 3), Is.EqualTo(WorldValue.FromInt(2)));
        }

        /// <summary>7 % -3 is -2.</summary>
        [Test]
        public void Modulo_NegativeIntDivisor_TakesDivisorSign()
        {
            Assert.That(Apply(7, EffectOperator.Modulo, -3), Is.EqualTo(WorldValue.FromInt(-2)));
        }

        /// <summary>long.MinValue % -1 is 0 instead of the runtime's overflow.</summary>
        [Test]
        public void Modulo_MinValueByMinusOne_ReturnsZero()
        {
            Assert.That(Apply(long.MinValue, EffectOperator.Modulo, -1), Is.EqualTo(WorldValue.FromInt(0)));
        }

        /// <summary>-7.5 % 2 is 0.5.</summary>
        [Test]
        public void Modulo_NegativeFloatDividend_TakesDivisorSign()
        {
            Assert.That(Apply(-7.5, EffectOperator.Modulo, 2), Is.EqualTo(WorldValue.FromFloat(0.5)));
        }

        /// <summary>7.5 % -2 is -0.5.</summary>
        [Test]
        public void Modulo_NegativeFloatDivisor_TakesDivisorSign()
        {
            Assert.That(Apply(7.5, EffectOperator.Modulo, -2), Is.EqualTo(WorldValue.FromFloat(-0.5)));
        }

        /// <summary>0.0 % -2.0 is -0.0.</summary>
        [Test]
        public void Modulo_ZeroByNegativeFloat_ReturnsNegativeZero()
        {
            var result = Apply(0.0, EffectOperator.Modulo, -2.0).AsFloat();

            Assert.That(double.IsNegativeInfinity(1.0 / result), Is.True);
        }

        /// <summary>Modulo by zero fails.</summary>
        [Test]
        public void Modulo_ByZero_ThrowsDivideByZeroException()
        {
            Assert.Throws<DivideByZeroException>(() => Apply(5, EffectOperator.Modulo, 0));
        }

        /// <summary>7 // 2 is 3.</summary>
        [Test]
        public void FloorDivide_PositiveInts_Truncates()
        {
            Assert.That(Apply(7, EffectOperator.FloorDivide, 2), Is.EqualTo(WorldValue.FromInt(3)));
        }

        /// <summary>-7 // 2 is -4.</summary>
        [Test]
        public void FloorDivide_NegativeIntDividend_RoundsDown()
        {
            Assert.That(Apply(-7, EffectOperator.FloorDivide, 2), Is.EqualTo(WorldValue.FromInt(-4)));
        }

        /// <summary>7 // -2 is -4.</summary>
        [Test]
        public void FloorDivide_NegativeIntDivisor_RoundsDown()
        {
            Assert.That(Apply(7, EffectOperator.FloorDivide, -2), Is.EqualTo(WorldValue.FromInt(-4)));
        }

        /// <summary>long.MinValue // -1 overflows.</summary>
        [Test]
        public void FloorDivide_MinValueByMinusOne_ThrowsOverflowException()
        {
            Assert.Throws<OverflowException>(() => Apply(long.MinValue, EffectOperator.FloorDivide, -1));
        }

        /// <summary>7.5 // 2 is 3.0.</summary>
        [Test]
        public void FloorDivide_Floats_ReturnsFloorAsFloat()
        {
            Assert.That(Apply(7.5, EffectOperator.FloorDivide, 2), Is.EqualTo(WorldValue.FromFloat(3.0)));
        }

        /// <summary>-7.5 // 2 is -4.0.</summary>
        [Test]
        public void FloorDivide_NegativeFloat_RoundsDown()
        {
            Assert.That(Apply(-7.5, EffectOperator.FloorDivide, 2), Is.EqualTo(WorldValue.FromFloat(-4.0)));
        }

        /// <summary>7 // 2.0 is the Float 3.0.</summary>
        [Test]
        public void FloorDivide_IntByFloat_ReturnsFloatKind()
        {
            Assert.That(Apply(7, EffectOperator.FloorDivide, 2.0), Is.EqualTo(WorldValue.FromFloat(3.0)));
        }

        /// <summary>Floor division by zero fails.</summary>
        [Test]
        public void FloorDivide_ByZero_ThrowsDivideByZeroException()
        {
            Assert.Throws<DivideByZeroException>(() => Apply(5.0, EffectOperator.FloorDivide, 0.0));
        }

        /// <summary>2 ** 10 is the Int 1024.</summary>
        [Test]
        public void Power_IntsNonNegativeExponent_ReturnsInt()
        {
            Assert.That(Apply(2, EffectOperator.Power, 10), Is.EqualTo(WorldValue.FromInt(1024)));
        }

        /// <summary>0 ** 0 is 1.</summary>
        [Test]
        public void Power_ZeroToZero_ReturnsOne()
        {
            Assert.That(Apply(0, EffectOperator.Power, 0), Is.EqualTo(WorldValue.FromInt(1)));
        }

        /// <summary>2 ** -1 is 0.5.</summary>
        [Test]
        public void Power_IntNegativeExponent_ReturnsFloat()
        {
            Assert.That(Apply(2, EffectOperator.Power, -1), Is.EqualTo(WorldValue.FromFloat(0.5)));
        }

        /// <summary>0 ** -1 fails.</summary>
        [Test]
        public void Power_ZeroToNegativeExponent_ThrowsDivideByZeroException()
        {
            Assert.Throws<DivideByZeroException>(() => Apply(0, EffectOperator.Power, -1));
        }

        /// <summary>2 ** 63 overflows a 64-bit integer.</summary>
        [Test]
        public void Power_IntOverflow_ThrowsOverflowException()
        {
            Assert.Throws<OverflowException>(() => Apply(2, EffectOperator.Power, 63));
        }

        /// <summary>NaN ** 0 is 1.0.</summary>
        [Test]
        public void Power_NaNToZero_ReturnsOne()
        {
            Assert.That(Apply(double.NaN, EffectOperator.Power, 0), Is.EqualTo(WorldValue.FromFloat(1.0)));
        }

        /// <summary>1 ** NaN is 1.0.</summary>
        [Test]
        public void Power_OneToNaN_ReturnsOne()
        {
            Assert.That(Apply(1.0, EffectOperator.Power, double.NaN), Is.EqualTo(WorldValue.FromFloat(1.0)));
        }

        /// <summary>-1 ** infinity is 1.0.</summary>
        [Test]
        public void Power_MinusOneToInfinity_ReturnsOne()
        {
            Assert.That(
                Apply(-1.0, EffectOperator.Power, double.PositiveInfinity),
                Is.EqualTo(WorldValue.FromFloat(1.0)));
        }

        /// <summary>-8.0 ** 0.5 has no real result.</summary>
        [Test]
        public void Power_NegativeBaseFractionalExponent_ThrowsWorldValueException()
        {
            Assert.Throws<WorldValueException>(() => Apply(-8.0, EffectOperator.Power, 0.5));
        }

        /// <summary>10.0 ** 400 overflows a double.</summary>
        [Test]
        public void Power_FloatOverflow_ThrowsOverflowException()
        {
            Assert.Throws<OverflowException>(() => Apply(10.0, EffectOperator.Power, 400));
        }

        /// <summary>An operator outside the enum fails.</summary>
        [Test]
        public void Apply_UndefinedOperator_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Apply(1, (EffectOperator)99, 1));
        }

        /// <summary>Arithmetic on numbers allocates no managed memory.</summary>
        [Test]
        public void Apply_Numbers_DoesNotAllocate()
        {
            var integer = WorldValue.FromInt(7);
            var real = WorldValue.FromFloat(2.5);
            ApplyAll(integer, real);

            Assert.That(() => ApplyAll(integer, real), Is.Not.AllocatingGCMemory());
        }

        private static WorldValue Apply(WorldValue current, EffectOperator op, WorldValue operand)
        {
            return WorldValue.Apply(current, op, operand);
        }

        private static void ApplyAll(WorldValue integer, WorldValue real)
        {
            WorldValue.Apply(integer, EffectOperator.Set, real);
            WorldValue.Apply(WorldValue.FromBool(true), EffectOperator.Not, integer);
            WorldValue.Apply(integer, EffectOperator.Add, integer);
            WorldValue.Apply(integer, EffectOperator.Subtract, real);
            WorldValue.Apply(integer, EffectOperator.Multiply, integer);
            WorldValue.Apply(integer, EffectOperator.Divide, real);
            WorldValue.Apply(integer, EffectOperator.Modulo, integer);
            WorldValue.Apply(real, EffectOperator.Modulo, real);
            WorldValue.Apply(integer, EffectOperator.FloorDivide, integer);
            WorldValue.Apply(real, EffectOperator.FloorDivide, real);
            WorldValue.Apply(integer, EffectOperator.Power, integer);
            WorldValue.Apply(real, EffectOperator.Power, real);
        }
    }
}
