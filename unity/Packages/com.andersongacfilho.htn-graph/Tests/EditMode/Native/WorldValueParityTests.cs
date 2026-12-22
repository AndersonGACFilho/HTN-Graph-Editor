namespace HtnGraph.Tests.Native
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>
    /// Parity of the native core with the C# core while both exist (#60): every worked example of
    /// #7 rules 8 and 12 to 17, and the Float texts of rule 22, evaluated by <see cref="WorldValue"/>
    /// and by the native core through the adapter, give the same kind, payload, exception type and
    /// message.
    /// </summary>
    public class WorldValueParityTests
    {
        private const double TwoToThe63 = 9223372036854775808.0;

        /// <summary>A comparison gives the same result, or the same exception and message, in both cores.</summary>
        /// <param name="current">Left value.</param>
        /// <param name="op">Operator.</param>
        /// <param name="expected">Right value.</param>
        [TestCaseSource(nameof(CompareCases))]
        public void Compare_WorkedExample_MatchesTheCSharpCore(WorldValue current, ConditionOperator op, WorldValue expected)
        {
            using var domain = new NativeDomain();
            using var state = new NativeWorldState(domain);
            var managed = Outcome(() => WorldValue.Compare(current, op, expected) ? "true" : "false");
            var native = Outcome(() => state.Compare(current, op, expected) ? "true" : "false");

            Assert.That(native, Is.EqualTo(managed));
        }

        /// <summary>An effect operator gives the same kind and payload, or the same exception and message, in both cores.</summary>
        /// <param name="current">Current value.</param>
        /// <param name="op">Operator.</param>
        /// <param name="operand">Operand.</param>
        [TestCaseSource(nameof(ApplyCases))]
        public void Apply_WorkedExample_MatchesTheCSharpCore(WorldValue current, EffectOperator op, WorldValue operand)
        {
            using var domain = new NativeDomain();
            using var state = new NativeWorldState(domain);
            var managed = Outcome(() => Describe(WorldValue.Apply(current, op, operand)));
            var native = Outcome(() => Describe(state.Apply(current, op, operand)));

            Assert.That(native, Is.EqualTo(managed));
        }

        /// <summary>The native text of a value is the C# core's <see cref="WorldValue.ToString"/>.</summary>
        /// <param name="value">The value.</param>
        [TestCaseSource(nameof(TextCases))]
        public void FormatValue_Example_MatchesTheCSharpText(WorldValue value)
        {
            using var domain = new NativeDomain();
            using var state = new NativeWorldState(domain);

            Assert.That(state.FormatValue(value), Is.EqualTo(value.ToString()));
        }

        private static IEnumerable<TestCaseData> CompareCases()
        {
            // Rule 8: exact Int-Float ordering, never through a double conversion of the Int.
            yield return Compare("Rule8_LargeIntEqualNearestFloat", I(9007199254740993), ConditionOperator.Equal, F(9007199254740992.0));
            yield return Compare("Rule8_LargeIntGreaterNearestFloat", I(9007199254740993), ConditionOperator.Greater, F(9007199254740992.0));
            yield return Compare("Rule8_NearestFloatLessLargeInt", F(9007199254740992.0), ConditionOperator.Less, I(9007199254740993));
            yield return Compare("Rule8_IntEqualNaN", I(1), ConditionOperator.Equal, F(double.NaN));
            yield return Compare("Rule8_IntLessOrEqualNaN", I(1), ConditionOperator.LessOrEqual, F(double.NaN));
            yield return Compare("Rule8_MaxIntLessTwoToThe63", I(long.MaxValue), ConditionOperator.Less, F(TwoToThe63));
            yield return Compare("Rule8_IntLessPositiveInfinity", I(5), ConditionOperator.Less, F(double.PositiveInfinity));
            yield return Compare("Rule8_MinIntEqualMinusTwoToThe63", I(long.MinValue), ConditionOperator.Equal, F(-TwoToThe63));
            yield return Compare("Rule8_IntGreaterNegativeInfinity", I(5), ConditionOperator.Greater, F(double.NegativeInfinity));
            yield return Compare("Rule8_IntLessFractionAbove", I(2), ConditionOperator.Less, F(2.5));
            yield return Compare("Rule8_NegativeIntLessNegativeFraction", I(-1), ConditionOperator.Less, F(-0.5));
            yield return Compare("Rule8_IntGreaterOrEqualEqualFloat", I(3), ConditionOperator.GreaterOrEqual, F(3.0));
            yield return Compare("Rule8_IntEqualFloat", I(1), ConditionOperator.Equal, F(1.0));

            // Rules 5 to 7 around them: Bool never a number, Strings only = and !=.
            yield return Compare("Rule5_BoolEqualOne", B(true), ConditionOperator.Equal, I(1));
            yield return Compare("Rule5_SameStrings", S("guard"), ConditionOperator.Equal, S("guard"));
            yield return Compare("Rule5_StringsDifferingByCase", S("guard"), ConditionOperator.Equal, S("Guard"));
            yield return Compare("Rule6_NaNNotEqualNaN", F(double.NaN), ConditionOperator.NotEqual, F(double.NaN));
            yield return Compare("Rule7_GreaterOnBool", B(true), ConditionOperator.Greater, I(1));
            yield return Compare("Rule7_LessOnString", S("a"), ConditionOperator.Less, S("b"));
        }

        private static IEnumerable<TestCaseData> ApplyCases()
        {
            // Rule 12: numbers only, the kind check before any zero check; Int only for Int op Int.
            yield return Apply("Rule12_BoolDividedByZero", B(true), EffectOperator.Divide, I(0));
            yield return Apply("Rule12_IntPlusBool", I(1), EffectOperator.Add, B(true));
            yield return Apply("Rule12_StringTimesInt", S("a"), EffectOperator.Multiply, I(2));
            yield return Apply("Rule12_IntModuloString", I(1), EffectOperator.Modulo, S("a"));
            yield return Apply("Rule12_TwoIntsAdd", I(2), EffectOperator.Add, I(3));
            yield return Apply("Rule12_IntPlusFloat", I(2), EffectOperator.Add, F(0.5));
            yield return Apply("Rule12_IntMinusFloat", I(3), EffectOperator.Subtract, F(0.5));

            // Rule 13: checked Int arithmetic, IEEE Floats.
            yield return Apply("Rule13_MaxIntPlusOne", I(long.MaxValue), EffectOperator.Add, I(1));
            yield return Apply("Rule13_MinIntMinusOne", I(long.MinValue), EffectOperator.Subtract, I(1));
            yield return Apply("Rule13_MaxIntTimesTwo", I(long.MaxValue), EffectOperator.Multiply, I(2));
            yield return Apply("Rule13_MinIntTimesMinusOne", I(long.MinValue), EffectOperator.Multiply, I(-1));
            yield return Apply("Rule13_LargeFloatsMultiply", F(1e308), EffectOperator.Multiply, F(10.0));
            yield return Apply("Rule13_IntsMultiply", I(-6), EffectOperator.Multiply, I(7));

            // Rule 14: '/' always Float, zero is an error.
            yield return Apply("Rule14_SevenDividedByTwo", I(7), EffectOperator.Divide, I(2));
            yield return Apply("Rule14_FourDividedByTwo", I(4), EffectOperator.Divide, I(2));
            yield return Apply("Rule14_DivideByIntZero", I(1), EffectOperator.Divide, I(0));
            yield return Apply("Rule14_DivideByNegativeFloatZero", F(1.0), EffectOperator.Divide, F(-0.0));

            // Rule 15: '%' takes the divisor's sign.
            yield return Apply("Rule15_MinusSevenModuloThree", I(-7), EffectOperator.Modulo, I(3));
            yield return Apply("Rule15_SevenModuloMinusThree", I(7), EffectOperator.Modulo, I(-3));
            yield return Apply("Rule15_MinusSevenPointFiveModuloTwo", F(-7.5), EffectOperator.Modulo, I(2));
            yield return Apply("Rule15_SevenPointFiveModuloMinusTwo", F(7.5), EffectOperator.Modulo, I(-2));
            yield return Apply("Rule15_ZeroModuloMinusTwo", F(0.0), EffectOperator.Modulo, F(-2.0));
            yield return Apply("Rule15_MinIntModuloMinusOne", I(long.MinValue), EffectOperator.Modulo, I(-1));
            yield return Apply("Rule15_ModuloByZero", I(5), EffectOperator.Modulo, I(0));

            // Rule 16: '//' floors.
            yield return Apply("Rule16_SevenFloorDivideTwo", I(7), EffectOperator.FloorDivide, I(2));
            yield return Apply("Rule16_MinusSevenFloorDivideTwo", I(-7), EffectOperator.FloorDivide, I(2));
            yield return Apply("Rule16_SevenFloorDivideMinusTwo", I(7), EffectOperator.FloorDivide, I(-2));
            yield return Apply("Rule16_MinIntFloorDivideMinusOne", I(long.MinValue), EffectOperator.FloorDivide, I(-1));
            yield return Apply("Rule16_SevenPointFiveFloorDivideTwo", F(7.5), EffectOperator.FloorDivide, I(2));
            yield return Apply("Rule16_MinusSevenPointFiveFloorDivideTwo", F(-7.5), EffectOperator.FloorDivide, I(2));
            yield return Apply("Rule16_SevenFloorDivideTwoPointZero", I(7), EffectOperator.FloorDivide, F(2.0));
            yield return Apply("Rule16_FloorDivideByZero", F(5.0), EffectOperator.FloorDivide, F(0.0));

            // Rule 17: '**' cases in order.
            yield return Apply("Rule17_TwoToTheTen", I(2), EffectOperator.Power, I(10));
            yield return Apply("Rule17_ZeroToTheZero", I(0), EffectOperator.Power, I(0));
            yield return Apply("Rule17_TwoToTheMinusOne", I(2), EffectOperator.Power, I(-1));
            yield return Apply("Rule17_ZeroToTheMinusOne", I(0), EffectOperator.Power, I(-1));
            yield return Apply("Rule17_TwoToTheSixtyThree", I(2), EffectOperator.Power, I(63));
            yield return Apply("Rule17_NaNToTheZero", F(double.NaN), EffectOperator.Power, I(0));
            yield return Apply("Rule17_OneToTheNaN", F(1.0), EffectOperator.Power, F(double.NaN));
            yield return Apply("Rule17_MinusOneToTheInfinity", F(-1.0), EffectOperator.Power, F(double.PositiveInfinity));
            yield return Apply("Rule17_FloatZeroToNegative", F(0.0), EffectOperator.Power, F(-1.0));
            yield return Apply("Rule17_MinusEightToTheHalf", F(-8.0), EffectOperator.Power, F(0.5));
            yield return Apply("Rule17_TenToTheFourHundred", F(10.0), EffectOperator.Power, I(400));
            yield return Apply("Rule17_TwoToTheHalf", F(2.0), EffectOperator.Power, F(0.5));
            yield return Apply("Rule17_MinusTwoToTheThree", F(-2.0), EffectOperator.Power, I(3));

            // Rules 10 and 11 around them.
            yield return Apply("Rule10_SetReturnsTheOperand", I(5), EffectOperator.Set, S("text"));
            yield return Apply("Rule11_NotTrue", B(true), EffectOperator.Not, B(false));
            yield return Apply("Rule11_NotOnInt", I(1), EffectOperator.Not, B(false));
        }

        private static IEnumerable<TestCaseData> TextCases()
        {
            yield return Text("Rule22_IntegralFloat", F(2.0));
            yield return Text("Rule22_Half", F(0.5));
            yield return Text("Rule22_Third", F(1.0 / 3.0));
            yield return Text("Rule22_PointOnePlusPointTwo", F(0.1 + 0.2));
            yield return Text("Rule22_TenToTheFourteen", F(1e14));
            yield return Text("Rule22_TenToTheFifteen", F(1e15));
            yield return Text("Rule22_TenToTheMinusFour", F(1e-4));
            yield return Text("Rule22_TenToTheMinusFive", F(1e-5));
            yield return Text("Rule22_SmallestSubnormal", F(double.Epsilon));
            yield return Text("Rule22_LargestDouble", F(double.MaxValue));
            yield return Text("Rule22_SeventeenDigitInteger", F(12345678901234567.0));
            yield return Text("Rule22_HalfAwayFromZeroAtSeventeen", F(-0.297611236572265625));
            yield return Text("Rule22_NegativeZero", F(-0.0));
            yield return Text("Rule22_NaN", F(double.NaN));
            yield return Text("Rule22_PositiveInfinity", F(double.PositiveInfinity));
            yield return Text("Rule22_NegativeInfinity", F(double.NegativeInfinity));
            yield return Text("Rule22_MinInt", I(long.MinValue));
            yield return Text("Rule22_False", B(false));
            yield return Text("Rule22_String", S("guard é"));
        }

        private static TestCaseData Compare(string name, WorldValue current, ConditionOperator op, WorldValue expected)
        {
            return new TestCaseData(current, op, expected).SetName("Compare_" + name);
        }

        private static TestCaseData Apply(string name, WorldValue current, EffectOperator op, WorldValue operand)
        {
            return new TestCaseData(current, op, operand).SetName("Apply_" + name);
        }

        private static TestCaseData Text(string name, WorldValue value)
        {
            return new TestCaseData(value).SetName("FormatValue_" + name);
        }

        private static WorldValue B(bool value)
        {
            return WorldValue.FromBool(value);
        }

        private static WorldValue I(long value)
        {
            return WorldValue.FromInt(value);
        }

        private static WorldValue F(double value)
        {
            return WorldValue.FromFloat(value);
        }

        private static WorldValue S(string value)
        {
            return WorldValue.FromString(value);
        }

        // Kind and exact payload: Float bits (so -0.0 differs from 0.0), every NaN alike.
        private static string Describe(WorldValue value)
        {
            switch (value.Kind)
            {
                case WorldValueKind.Float:
                    var real = value.AsFloat();
                    return "Float " + (double.IsNaN(real)
                        ? "NaN"
                        : BitConverter.DoubleToInt64Bits(real).ToString("X16", CultureInfo.InvariantCulture));
                default:
                    return value.Kind + " " + value;
            }
        }

        private static string Outcome(Func<string> call)
        {
            try
            {
                return call();
            }
            catch (Exception exception)
            {
                return exception.GetType().FullName + ": " + exception.Message;
            }
        }
    }
}
