namespace HtnGraph.World
{
    using System;
    using System.Globalization;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;

    /// <summary>
    /// Immutable value of one world state key: a bool, a 64-bit integer, a double or a string.
    /// </summary>
    public readonly struct WorldValue : IEquatable<WorldValue>
    {
        private const double TwoToThe63 = 9223372036854775808.0;
        private const int NaNHash = 0x7FF80000;

        private readonly long _bits;
        private readonly string _text;

        private WorldValue(WorldValueKind kind, long bits, string text)
        {
            Kind = kind;
            _bits = bits;
            _text = text;
        }

        private enum Ordering
        {
            Less,
            Equal,
            Greater,
            Unordered,
        }

        /// <summary>Kind of the value. default(WorldValue) is Bool false.</summary>
        public WorldValueKind Kind { get; }

        /// <summary>Whether the value is Int or Float (Bool is not a number).</summary>
        public bool IsNumber => Kind == WorldValueKind.Int || Kind == WorldValueKind.Float;

        private double FloatPayload => BitConverter.Int64BitsToDouble(_bits);

        /// <summary>Creates a Bool value.</summary>
        /// <param name="value">The boolean.</param>
        /// <returns>The value.</returns>
        public static WorldValue FromBool(bool value)
        {
            return new WorldValue(WorldValueKind.Bool, value ? 1 : 0, null);
        }

        /// <summary>Creates an Int value.</summary>
        /// <param name="value">The integer.</param>
        /// <returns>The value.</returns>
        public static WorldValue FromInt(long value)
        {
            return new WorldValue(WorldValueKind.Int, value, null);
        }

        /// <summary>Creates a Float value.</summary>
        /// <param name="value">The double.</param>
        /// <returns>The value.</returns>
        public static WorldValue FromFloat(double value)
        {
            return new WorldValue(WorldValueKind.Float, BitConverter.DoubleToInt64Bits(value), null);
        }

        /// <summary>Creates a String value.</summary>
        /// <param name="value">The string.</param>
        /// <returns>The value.</returns>
        /// <exception cref="ArgumentNullException">value is null.</exception>
        public static WorldValue FromString(string value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            return new WorldValue(WorldValueKind.String, 0, value);
        }

        /// <summary>Converts a bool to a Bool value.</summary>
        /// <param name="value">The boolean.</param>
        public static implicit operator WorldValue(bool value)
        {
            return FromBool(value);
        }

        /// <summary>Converts an int to an Int value.</summary>
        /// <param name="value">The integer.</param>
        public static implicit operator WorldValue(int value)
        {
            return FromInt(value);
        }

        /// <summary>Converts a long to an Int value.</summary>
        /// <param name="value">The integer.</param>
        public static implicit operator WorldValue(long value)
        {
            return FromInt(value);
        }

        /// <summary>
        /// Converts a float to a Float value through (double)value, so 0.1f becomes
        /// 0.10000000149011612; write 0.1 for the double 0.1.
        /// </summary>
        /// <param name="value">The float.</param>
        public static implicit operator WorldValue(float value)
        {
            return FromFloat(value);
        }

        /// <summary>Converts a double to a Float value.</summary>
        /// <param name="value">The double.</param>
        public static implicit operator WorldValue(double value)
        {
            return FromFloat(value);
        }

        /// <summary>Converts a string to a String value.</summary>
        /// <param name="value">The string.</param>
        /// <exception cref="ArgumentNullException">value is null.</exception>
        public static implicit operator WorldValue(string value)
        {
            return FromString(value);
        }

        /// <summary>Evaluates "current op expected" with the spec's comparison semantics.</summary>
        /// <param name="current">The value in the world state.</param>
        /// <param name="op">The comparison operator.</param>
        /// <param name="expected">The value the condition expects.</param>
        /// <returns>Whether the condition holds.</returns>
        /// <exception cref="WorldValueException">An ordering operator gets a non-number.</exception>
        /// <exception cref="ArgumentOutOfRangeException">op is outside the enum.</exception>
        public static bool Compare(WorldValue current, ConditionOperator op, WorldValue expected)
        {
            switch (op)
            {
                case ConditionOperator.Equal:
                    return AreEqual(current, expected);
                case ConditionOperator.NotEqual:
                    return !AreEqual(current, expected);
                case ConditionOperator.Greater:
                    return Order(current, op, expected) == Ordering.Greater;
                case ConditionOperator.Less:
                    return Order(current, op, expected) == Ordering.Less;
                case ConditionOperator.GreaterOrEqual:
                    var greaterOrEqual = Order(current, op, expected);
                    return greaterOrEqual == Ordering.Greater || greaterOrEqual == Ordering.Equal;
                case ConditionOperator.LessOrEqual:
                    var lessOrEqual = Order(current, op, expected);
                    return lessOrEqual == Ordering.Less || lessOrEqual == Ordering.Equal;
                default:
                    throw new ArgumentOutOfRangeException(nameof(op), op, "Invalid condition operator");
            }
        }

        /// <summary>
        /// Returns the result of applying op with operand to current, with the spec's arithmetic
        /// semantics.
        /// </summary>
        /// <param name="current">The value in the world state.</param>
        /// <param name="op">The effect operator.</param>
        /// <param name="operand">The effect's operand; ignored by Not.</param>
        /// <returns>The new value.</returns>
        /// <exception cref="WorldValueException">The operator does not accept the kinds involved.</exception>
        /// <exception cref="DivideByZeroException">
        /// Divide, Modulo or FloorDivide by zero, or zero raised to a negative power.
        /// </exception>
        /// <exception cref="OverflowException">
        /// An Int result does not fit in 64 bits, or a Float power overflows.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">op is outside the enum.</exception>
        public static WorldValue Apply(WorldValue current, EffectOperator op, WorldValue operand)
        {
            switch (op)
            {
                case EffectOperator.Set:
                    return operand;
                case EffectOperator.Not:
                    if (current.Kind != WorldValueKind.Bool)
                    {
                        throw new WorldValueException(
                            "Operator 'not' requires a Bool value. Got " + current.Kind + ".");
                    }

                    return FromBool(current._bits == 0);
                case EffectOperator.Add:
                case EffectOperator.Subtract:
                case EffectOperator.Multiply:
                case EffectOperator.Divide:
                case EffectOperator.Modulo:
                case EffectOperator.Power:
                case EffectOperator.FloorDivide:
                    if (!current.IsNumber || !operand.IsNumber)
                    {
                        throw new WorldValueException("Operator '" + OperatorSymbols.ToSymbol(op)
                            + "' requires numeric values. Got " + current.Kind + " and " + operand.Kind + ".");
                    }

                    return Arithmetic(current, op, operand);
                default:
                    throw new ArgumentOutOfRangeException(nameof(op), op, "Invalid effect operator");
            }
        }

        /// <summary>Returns the boolean payload.</summary>
        /// <returns>The boolean.</returns>
        /// <exception cref="InvalidOperationException">Kind is not Bool.</exception>
        public bool AsBool()
        {
            RequireKind(WorldValueKind.Bool);
            return _bits != 0;
        }

        /// <summary>Returns the integer payload.</summary>
        /// <returns>The integer.</returns>
        /// <exception cref="InvalidOperationException">Kind is not Int.</exception>
        public long AsInt()
        {
            RequireKind(WorldValueKind.Int);
            return _bits;
        }

        /// <summary>Returns the floating-point payload.</summary>
        /// <returns>The double.</returns>
        /// <exception cref="InvalidOperationException">Kind is not Float.</exception>
        public double AsFloat()
        {
            RequireKind(WorldValueKind.Float);
            return FloatPayload;
        }

        /// <summary>Returns the string payload.</summary>
        /// <returns>The string.</returns>
        /// <exception cref="InvalidOperationException">Kind is not String.</exception>
        public string AsString()
        {
            RequireKind(WorldValueKind.String);
            return _text;
        }

        /// <summary>Returns an Int or Float value as a double.</summary>
        /// <returns>The number as a double.</returns>
        /// <exception cref="InvalidOperationException">The value is not a number.</exception>
        public double ToDouble()
        {
            switch (Kind)
            {
                case WorldValueKind.Int:
                    return _bits;
                case WorldValueKind.Float:
                    return FloatPayload;
                default:
                    throw new InvalidOperationException("Expected Int or Float but the value is " + Kind + ".");
            }
        }

        /// <summary>Strict equality: same kind and same payload (not the Equal operator's semantics).</summary>
        /// <param name="other">The value to compare with.</param>
        /// <returns>Whether kind and payload are the same.</returns>
        public bool Equals(WorldValue other)
        {
            if (Kind != other.Kind)
            {
                return false;
            }

            switch (Kind)
            {
                case WorldValueKind.Float:
                    return FloatPayload.Equals(other.FloatPayload);
                case WorldValueKind.String:
                    return string.Equals(_text, other._text, StringComparison.Ordinal);
                default:
                    return _bits == other._bits;
            }
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return obj is WorldValue other && Equals(other);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            int payload;
            switch (Kind)
            {
                case WorldValueKind.Float:
                    var value = FloatPayload;
                    payload = double.IsNaN(value) ? NaNHash : value == 0.0 ? 0.0.GetHashCode() : value.GetHashCode();
                    break;
                case WorldValueKind.String:
                    payload = StringComparer.Ordinal.GetHashCode(_text);
                    break;
                default:
                    payload = _bits.GetHashCode();
                    break;
            }

            return unchecked(((int)Kind * 397) ^ payload);
        }

        /// <summary>
        /// Invariant-culture text of the payload: true/false, decimal digits, the raw string, or the
        /// round-trip form of a double with ".0" for integral values (NaN, Infinity, -Infinity).
        /// </summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            switch (Kind)
            {
                case WorldValueKind.Bool:
                    return _bits != 0 ? "true" : "false";
                case WorldValueKind.Int:
                    return _bits.ToString(CultureInfo.InvariantCulture);
                case WorldValueKind.String:
                    return _text;
                default:
                    return FormatFloat(FloatPayload);
            }
        }

        private static string FormatFloat(double value)
        {
            if (double.IsNaN(value))
            {
                return "NaN";
            }

            if (double.IsPositiveInfinity(value))
            {
                return "Infinity";
            }

            if (double.IsNegativeInfinity(value))
            {
                return "-Infinity";
            }

            var text = value.ToString("R", CultureInfo.InvariantCulture);
            foreach (var character in text)
            {
                if (character == '.' || char.IsLetter(character))
                {
                    return text;
                }
            }

            return text + ".0";
        }

        private static bool AreEqual(WorldValue left, WorldValue right)
        {
            switch (left.Kind)
            {
                case WorldValueKind.Bool:
                    return right.Kind == WorldValueKind.Bool && left._bits == right._bits;
                case WorldValueKind.Int:
                    return right.Kind == WorldValueKind.Int
                        ? left._bits == right._bits
                        : right.Kind == WorldValueKind.Float
                            && OrderIntFloat(left._bits, right.FloatPayload) == Ordering.Equal;
                case WorldValueKind.Float:
                    return right.Kind == WorldValueKind.Float
                        ? left.FloatPayload == right.FloatPayload
                        : right.Kind == WorldValueKind.Int
                            && OrderIntFloat(right._bits, left.FloatPayload) == Ordering.Equal;
                default:
                    return right.Kind == WorldValueKind.String
                        && string.Equals(left._text, right._text, StringComparison.Ordinal);
            }
        }

        private static Ordering Order(WorldValue left, ConditionOperator op, WorldValue right)
        {
            if (!left.IsNumber || !right.IsNumber)
            {
                throw new WorldValueException("Operator '" + OperatorSymbols.ToSymbol(op)
                    + "' requires numeric values. Got " + left.Kind + " and " + right.Kind + ".");
            }

            if (left.Kind == WorldValueKind.Int)
            {
                if (right.Kind == WorldValueKind.Int)
                {
                    return left._bits < right._bits ? Ordering.Less
                        : left._bits > right._bits ? Ordering.Greater : Ordering.Equal;
                }

                return OrderIntFloat(left._bits, right.FloatPayload);
            }

            if (right.Kind == WorldValueKind.Int)
            {
                return Reverse(OrderIntFloat(right._bits, left.FloatPayload));
            }

            var a = left.FloatPayload;
            var b = right.FloatPayload;
            return a < b ? Ordering.Less : a > b ? Ordering.Greater : a == b ? Ordering.Equal : Ordering.Unordered;
        }

        // Exact ordering of a long against a double, without converting the long to double.
        private static Ordering OrderIntFloat(long a, double b)
        {
            if (double.IsNaN(b))
            {
                return Ordering.Unordered;
            }

            if (b >= TwoToThe63)
            {
                return Ordering.Less;
            }

            if (b < -TwoToThe63)
            {
                return Ordering.Greater;
            }

            var floor = Math.Floor(b);
            var floorAsLong = (long)floor;
            if (a < floorAsLong)
            {
                return Ordering.Less;
            }

            if (a > floorAsLong)
            {
                return Ordering.Greater;
            }

            return b > floor ? Ordering.Less : Ordering.Equal;
        }

        private static Ordering Reverse(Ordering ordering)
        {
            switch (ordering)
            {
                case Ordering.Less:
                    return Ordering.Greater;
                case Ordering.Greater:
                    return Ordering.Less;
                default:
                    return ordering;
            }
        }

        private static WorldValue Arithmetic(WorldValue current, EffectOperator op, WorldValue operand)
        {
            var bothInt = current.Kind == WorldValueKind.Int && operand.Kind == WorldValueKind.Int;
            switch (op)
            {
                case EffectOperator.Add:
                    return bothInt ? FromInt(CheckedAdd(current._bits, operand._bits))
                        : FromFloat(current.ToDouble() + operand.ToDouble());
                case EffectOperator.Subtract:
                    return bothInt ? FromInt(CheckedSubtract(current._bits, operand._bits))
                        : FromFloat(current.ToDouble() - operand.ToDouble());
                case EffectOperator.Multiply:
                    return bothInt ? FromInt(CheckedMultiply(current._bits, operand._bits, "*"))
                        : FromFloat(current.ToDouble() * operand.ToDouble());
                case EffectOperator.Divide:
                    RequireNonZero(operand, "Cannot divide by zero");
                    return FromFloat(current.ToDouble() / operand.ToDouble());
                case EffectOperator.Modulo:
                    RequireNonZero(operand, "Cannot modulo by zero");
                    return bothInt ? FromInt(IntModulo(current._bits, operand._bits))
                        : FromFloat(FloatModulo(current.ToDouble(), operand.ToDouble()));
                case EffectOperator.FloorDivide:
                    RequireNonZero(operand, "Cannot floor-divide by zero");
                    return bothInt ? FromInt(IntFloorDivide(current._bits, operand._bits))
                        : FromFloat(FloatFloorDivide(current.ToDouble(), operand.ToDouble()));
                default:
                    return bothInt && operand._bits >= 0
                        ? FromInt(IntPower(current._bits, operand._bits))
                        : FromFloat(FloatPower(current.ToDouble(), operand.ToDouble()));
            }
        }

        private static void RequireNonZero(WorldValue operand, string message)
        {
            var isZero = operand.Kind == WorldValueKind.Int ? operand._bits == 0 : operand.FloatPayload == 0.0;
            if (isZero)
            {
                throw new DivideByZeroException(message);
            }
        }

        private static long CheckedAdd(long a, long b)
        {
            var result = unchecked(a + b);
            if (((a ^ result) & (b ^ result)) < 0)
            {
                throw IntOverflow(a, "+", b);
            }

            return result;
        }

        private static long CheckedSubtract(long a, long b)
        {
            var result = unchecked(a - b);
            if (((a ^ b) & (a ^ result)) < 0)
            {
                throw IntOverflow(a, "-", b);
            }

            return result;
        }

        private static long CheckedMultiply(long a, long b, string symbol)
        {
            try
            {
                return checked(a * b);
            }
            catch (OverflowException)
            {
                throw IntOverflow(a, symbol, b);
            }
        }

        private static long IntModulo(long a, long b)
        {
            if (b == -1)
            {
                return 0;
            }

            var remainder = a % b;
            if (remainder != 0 && (remainder < 0) != (b < 0))
            {
                remainder += b;
            }

            return remainder;
        }

        private static double FloatModulo(double a, double b)
        {
            var remainder = a % b;
            if (remainder != 0.0)
            {
                if ((remainder < 0.0) != (b < 0.0))
                {
                    remainder += b;
                }

                return remainder;
            }

            return CopySign(0.0, b);
        }

        private static long IntFloorDivide(long a, long b)
        {
            if (a == long.MinValue && b == -1)
            {
                throw IntOverflow(a, "//", b);
            }

            var quotient = a / b;
            if (a % b != 0 && (a < 0) != (b < 0))
            {
                quotient -= 1;
            }

            return quotient;
        }

        // CPython float_floor_div through float_divmod.
        private static double FloatFloorDivide(double a, double b)
        {
            var mod = a % b;
            var div = (a - mod) / b;
            if (mod != 0.0 && (b < 0.0) != (mod < 0.0))
            {
                div -= 1.0;
            }

            if (div != 0.0)
            {
                var floorDiv = Math.Floor(div);
                if (div - floorDiv > 0.5)
                {
                    floorDiv += 1.0;
                }

                return floorDiv;
            }

            return CopySign(0.0, a / b);
        }

        private static long IntPower(long baseValue, long exponent)
        {
            long result = 1;
            var factor = baseValue;
            var remaining = exponent;
            while (remaining > 0)
            {
                if ((remaining & 1) == 1)
                {
                    result = CheckedPowerStep(result, factor, baseValue, exponent);
                }

                remaining >>= 1;
                if (remaining > 0)
                {
                    factor = CheckedPowerStep(factor, factor, baseValue, exponent);
                }
            }

            return result;
        }

        private static long CheckedPowerStep(long a, long b, long baseValue, long exponent)
        {
            try
            {
                return checked(a * b);
            }
            catch (OverflowException)
            {
                throw IntOverflow(baseValue, "**", exponent);
            }
        }

        private static double FloatPower(double a, double b)
        {
            if (b == 0.0 || a == 1.0 || (a == -1.0 && double.IsInfinity(b)))
            {
                return 1.0;
            }

            if (a == 0.0 && b < 0.0)
            {
                throw new DivideByZeroException("Cannot raise zero to a negative power");
            }

            var finite = IsFinite(a) && IsFinite(b);
            if (a < 0.0 && finite && b != Math.Floor(b))
            {
                throw new WorldValueException("Operator '**' has no real result for base "
                    + FormatFloat(a) + " and exponent " + FormatFloat(b) + ".");
            }

            var result = Math.Pow(a, b);
            if (double.IsInfinity(result) && finite)
            {
                throw new OverflowException(
                    "Operator '**' overflows a double: " + FormatFloat(a) + " ** " + FormatFloat(b) + ".");
            }

            return result;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static double CopySign(double magnitude, double sign)
        {
            var absolute = Math.Abs(magnitude);
            return BitConverter.DoubleToInt64Bits(sign) < 0 ? -absolute : absolute;
        }

        private static OverflowException IntOverflow(long a, string symbol, long b)
        {
            return new OverflowException("Operator '" + symbol + "' overflows a 64-bit integer: "
                + a.ToString(CultureInfo.InvariantCulture) + " " + symbol + " "
                + b.ToString(CultureInfo.InvariantCulture) + ".");
        }

        private void RequireKind(WorldValueKind kind)
        {
            if (Kind != kind)
            {
                throw new InvalidOperationException("Expected " + kind + " but the value is " + Kind + ".");
            }
        }
    }
}
