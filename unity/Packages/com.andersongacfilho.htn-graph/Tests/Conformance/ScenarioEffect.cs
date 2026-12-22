namespace HtnGraph.Tests.Conformance
{
    /// <summary>One effect of a fixture: state key, operator symbol and operand.</summary>
    public sealed class ScenarioEffect
    {
        /// <summary>Creates the value with every field.</summary>
        /// <param name="key">World state key.</param>
        /// <param name="op">Operator symbol: =, +, -, *, /, %, **, //, not.</param>
        /// <param name="value">Operand; absent (null) for "not".</param>
        public ScenarioEffect(string key, string op, ScenarioValue? value)
        {
            Key = key;
            Operator = op;
            Value = value;
        }

        /// <summary>World state key.</summary>
        public string Key { get; }

        /// <summary>Operator symbol: =, +, -, *, /, %, **, //, not.</summary>
        public string Operator { get; }

        /// <summary>Operand; absent (null) for "not".</summary>
        public ScenarioValue? Value { get; }
    }
}
