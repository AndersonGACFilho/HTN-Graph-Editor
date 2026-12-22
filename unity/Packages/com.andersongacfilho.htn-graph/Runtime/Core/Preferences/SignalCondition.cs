namespace HtnGraph.Preferences
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using HtnGraph.Conditions;

    /// <summary>Condition on an external signal.</summary>
    public sealed class SignalCondition
    {
        /// <summary>Creates the condition.</summary>
        /// <param name="signal">The signal name.</param>
        /// <param name="operator">The comparison.</param>
        /// <param name="value">The value compared against.</param>
        /// <exception cref="ArgumentException">Empty name, or non-finite value.</exception>
        public SignalCondition(string signal, ConditionOperator @operator, double value)
        {
            if (string.IsNullOrWhiteSpace(signal))
            {
                throw new ArgumentException("A signal condition requires a signal name.", nameof(signal));
            }

            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentException("Signal '" + signal + "' must be finite, got " + value.ToString("R", CultureInfo.InvariantCulture) + ".", nameof(value));
            }

            Signal = signal;
            Operator = @operator;
            Value = value;
        }

        /// <summary>The signal name.</summary>
        public string Signal { get; }

        /// <summary>The comparison.</summary>
        public ConditionOperator Operator { get; }

        /// <summary>The value compared against.</summary>
        public double Value { get; }

        /// <summary>False when the signal is absent; otherwise compares the signal with the value (equality is exact).</summary>
        /// <param name="signals">The signals.</param>
        /// <returns>Whether the condition holds.</returns>
        public bool IsSatisfied(IReadOnlyDictionary<string, double> signals)
        {
            if (signals == null || !signals.TryGetValue(Signal, out var current))
            {
                return false;
            }

            switch (Operator)
            {
                case ConditionOperator.Equal:
                    return current.Equals(Value);
                case ConditionOperator.NotEqual:
                    return !current.Equals(Value);
                case ConditionOperator.Greater:
                    return current > Value;
                case ConditionOperator.Less:
                    return current < Value;
                case ConditionOperator.GreaterOrEqual:
                    return current >= Value;
                default:
                    return current <= Value;
            }
        }
    }
}
