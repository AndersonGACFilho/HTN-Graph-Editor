namespace HtnGraph.Conditions
{
    using System;
    using HtnGraph.World;

    /// <summary>Immutable test of one world state key against an expected value.</summary>
    public sealed class Condition : IEquatable<Condition>
    {
        /// <summary>Creates a condition.</summary>
        /// <param name="key">World state key tested.</param>
        /// <param name="op">Comparison operator.</param>
        /// <param name="expected">Value the current value is compared with.</param>
        /// <exception cref="ArgumentNullException">key is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">op is not a defined operator.</exception>
        /// <exception cref="WorldValueException">An ordering operator gets a non-numeric expected value.</exception>
        public Condition(string key, ConditionOperator op, WorldValue expected)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            var symbol = OperatorSymbols.ToSymbol(op);
            if (IsOrdering(op) && !expected.IsNumber)
            {
                throw new WorldValueException("Operator '" + symbol + "' requires a numeric expected value for key '"
                    + key + "'. Got " + expected.Kind + ".");
            }

            Operator = op;
            Expected = expected;
        }

        /// <summary>World state key tested.</summary>
        public string Key { get; }

        /// <summary>Comparison operator.</summary>
        public ConditionOperator Operator { get; }

        /// <summary>Value the current value is compared with.</summary>
        public WorldValue Expected { get; }

        /// <summary>
        /// True when the key is present and "current op expected" holds; false when the key is absent.
        /// </summary>
        /// <param name="state">The state to test.</param>
        /// <returns>Whether the condition holds.</returns>
        /// <exception cref="ArgumentNullException">state is null.</exception>
        /// <exception cref="WorldValueException">The key holds a value the operator cannot compare.</exception>
        public bool IsSatisfied(IReadOnlyWorldState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (!state.TryGetValue(Key, out var current))
            {
                return false;
            }

            try
            {
                return WorldValue.Compare(current, Operator, Expected);
            }
            catch (WorldValueException exception)
            {
                throw new WorldValueException("Condition '" + this + "': " + exception.Message);
            }
        }

        /// <summary>Same key (ordinal), operator and strictly equal expected value.</summary>
        /// <param name="other">The condition to compare with.</param>
        /// <returns>Whether both conditions are the same.</returns>
        public bool Equals(Condition other)
        {
            return other != null
                && string.Equals(Key, other.Key, StringComparison.Ordinal)
                && Operator == other.Operator
                && Expected.Equals(other.Expected);
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return Equals(obj as Condition);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                var hash = StringComparer.Ordinal.GetHashCode(Key);
                hash = (hash * 397) ^ (int)Operator;
                return (hash * 397) ^ Expected.GetHashCode();
            }
        }

        /// <summary>Text such as "Ammo &gt; 0" or "Name = \"Bob\"".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return Key + " " + OperatorSymbols.ToSymbol(Operator) + " " + FormatValue(Expected);
        }

        internal static string FormatValue(WorldValue value)
        {
            return value.Kind == WorldValueKind.String ? "\"" + value.AsString() + "\"" : value.ToString();
        }

        private static bool IsOrdering(ConditionOperator op)
        {
            return op == ConditionOperator.Greater
                || op == ConditionOperator.Less
                || op == ConditionOperator.GreaterOrEqual
                || op == ConditionOperator.LessOrEqual;
        }
    }
}
