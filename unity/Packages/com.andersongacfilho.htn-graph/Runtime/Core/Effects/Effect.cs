namespace HtnGraph.Effects
{
    using System;
    using HtnGraph.World;

    /// <summary>Immutable change of one world state key.</summary>
    public sealed class Effect : IEquatable<Effect>
    {
        /// <summary>
        /// Creates an effect; value is ignored by Not, defaultValue is the start value for a missing key.
        /// </summary>
        /// <param name="key">World state key written.</param>
        /// <param name="op">Operator.</param>
        /// <param name="value">Operand; ignored by Not.</param>
        /// <param name="defaultValue">Start value when the key is missing, or null for none.</param>
        /// <exception cref="ArgumentNullException">key is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">op is not a defined operator.</exception>
        /// <exception cref="WorldValueException">value or defaultValue has a kind the operator rejects.</exception>
        /// <exception cref="ArgumentException">Set with a default, or Divide/Modulo/FloorDivide by a zero value.</exception>
        public Effect(string key, EffectOperator op, WorldValue value = default, WorldValue? defaultValue = null)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            var symbol = OperatorSymbols.ToSymbol(op);
            switch (op)
            {
                case EffectOperator.Set:
                    if (defaultValue.HasValue)
                    {
                        throw new ArgumentException("Operator '=' does not use a Default (key '" + key + "').", nameof(defaultValue));
                    }

                    break;
                case EffectOperator.Not:
                    if (defaultValue.HasValue && defaultValue.Value.Kind != WorldValueKind.Bool)
                    {
                        throw new WorldValueException("Operator 'not' requires a Bool default for key '" + key
                            + "'. Got " + defaultValue.Value.Kind + ".");
                    }

                    break;
                default:
                    RequireNumber(symbol, key, value);
                    if (defaultValue.HasValue)
                    {
                        RequireNumber(symbol, key, defaultValue.Value);
                    }

                    if (IsDivision(op) && IsZero(value))
                    {
                        throw new ArgumentException("Operator '" + symbol + "' on key '" + key + "' would divide by zero.", nameof(value));
                    }

                    break;
            }

            Operator = op;
            Value = value;
            Default = defaultValue;
        }

        /// <summary>World state key written.</summary>
        public string Key { get; }

        /// <summary>Operator.</summary>
        public EffectOperator Operator { get; }

        /// <summary>Operand; meaningless for Not.</summary>
        public WorldValue Value { get; }

        /// <summary>Start value when the key is missing, or null for none.</summary>
        public WorldValue? Default { get; }

        /// <summary>Computes the new value of Key from the state and writes it with Set.</summary>
        /// <param name="state">The state to change.</param>
        /// <exception cref="ArgumentNullException">state is null.</exception>
        /// <exception cref="MissingWorldKeyException">Key is missing, the operator is not Set and there is no Default.</exception>
        /// <exception cref="WorldValueException">The current value has a kind the operator rejects.</exception>
        /// <exception cref="DivideByZeroException">Raised by WorldValue.Apply.</exception>
        /// <exception cref="OverflowException">Raised by WorldValue.Apply.</exception>
        public void Apply(WorldState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (Operator == EffectOperator.Set)
            {
                state.Set(Key, Value);
                return;
            }

            if (!state.TryGetValue(Key, out var current))
            {
                if (!Default.HasValue)
                {
                    throw new MissingWorldKeyException(Key, Operator);
                }

                current = Default.Value;
            }

            WorldValue result;
            try
            {
                result = WorldValue.Apply(current, Operator, Value);
            }
            catch (WorldValueException exception)
            {
                throw new WorldValueException("Effect '" + this + "': " + exception.Message);
            }

            state.Set(Key, result);
        }

        /// <summary>Same key (ordinal), operator, value and default (strict equality).</summary>
        /// <param name="other">The effect to compare with.</param>
        /// <returns>Whether both effects are the same.</returns>
        public bool Equals(Effect other)
        {
            return other != null
                && string.Equals(Key, other.Key, StringComparison.Ordinal)
                && Operator == other.Operator
                && Value.Equals(other.Value)
                && Default.HasValue == other.Default.HasValue
                && (!Default.HasValue || Default.Value.Equals(other.Default.Value));
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return Equals(obj as Effect);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                var hash = StringComparer.Ordinal.GetHashCode(Key);
                hash = (hash * 397) ^ (int)Operator;
                hash = (hash * 397) ^ Value.GetHashCode();
                return (hash * 397) ^ (Default.HasValue ? Default.Value.GetHashCode() : 0);
            }
        }

        /// <summary>Text such as "Ammo - 1 (default 10)", "HasC = true", "not WeaponReady".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            var text = Operator == EffectOperator.Not
                ? "not " + Key
                : Key + " " + OperatorSymbols.ToSymbol(Operator) + " " + Format(Value);
            return Default.HasValue ? text + " (default " + Format(Default.Value) + ")" : text;
        }

        private static string Format(WorldValue value)
        {
            return value.Kind == WorldValueKind.String ? "\"" + value.AsString() + "\"" : value.ToString();
        }

        private static void RequireNumber(string symbol, string key, WorldValue value)
        {
            if (!value.IsNumber)
            {
                throw new WorldValueException("Operator '" + symbol + "' requires a numeric value for key '" + key
                    + "'. Got " + value.Kind + ".");
            }
        }

        private static bool IsDivision(EffectOperator op)
        {
            return op == EffectOperator.Divide || op == EffectOperator.Modulo || op == EffectOperator.FloorDivide;
        }

        private static bool IsZero(WorldValue value)
        {
            return value.Kind == WorldValueKind.Int ? value.AsInt() == 0 : value.AsFloat() == 0.0;
        }
    }
}
