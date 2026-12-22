namespace HtnGraph.Tests.Conformance
{
    /// <summary>One condition of a fixture: state key, operator symbol and expected value.</summary>
    public sealed class ScenarioCondition
    {
        /// <summary>Creates the value with every field.</summary>
        /// <param name="key">World state key.</param>
        /// <param name="op">Operator symbol: =, !=, &gt;, &lt;, &gt;=, &lt;=.</param>
        /// <param name="expected">Expected value.</param>
        public ScenarioCondition(string key, string op, ScenarioValue expected)
        {
            Key = key;
            Operator = op;
            Expected = expected;
        }

        /// <summary>World state key.</summary>
        public string Key { get; }

        /// <summary>Operator symbol: =, !=, &gt;, &lt;, &gt;=, &lt;=.</summary>
        public string Operator { get; }

        /// <summary>Expected value.</summary>
        public ScenarioValue Expected { get; }
    }
}
