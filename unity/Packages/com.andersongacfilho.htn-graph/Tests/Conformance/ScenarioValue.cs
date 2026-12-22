namespace HtnGraph.Tests.Conformance
{
    using System.Globalization;

    /// <summary>A literal from a fixture, keeping the integer/float distinction of the JSON text.</summary>
    public readonly struct ScenarioValue
    {
        private ScenarioValue(
            ScenarioValueKind kind, bool boolValue, long intValue, double floatValue, string stringValue)
        {
            Kind = kind;
            BoolValue = boolValue;
            IntValue = intValue;
            FloatValue = floatValue;
            StringValue = stringValue;
        }

        /// <summary>Kind of the literal.</summary>
        public ScenarioValueKind Kind { get; }

        /// <summary>Boolean payload; valid when Kind is Bool.</summary>
        public bool BoolValue { get; }

        /// <summary>Integer payload; valid when Kind is Int.</summary>
        public long IntValue { get; }

        /// <summary>Floating-point payload; valid when Kind is Float.</summary>
        public double FloatValue { get; }

        /// <summary>String payload; valid when Kind is String.</summary>
        public string StringValue { get; }

        /// <summary>Creates a Bool literal.</summary>
        /// <param name="value">The boolean payload.</param>
        /// <returns>The literal.</returns>
        public static ScenarioValue FromBool(bool value)
        {
            return new ScenarioValue(ScenarioValueKind.Bool, value, 0, 0, null);
        }

        /// <summary>Creates an Int literal.</summary>
        /// <param name="value">The integer payload.</param>
        /// <returns>The literal.</returns>
        public static ScenarioValue FromInt(long value)
        {
            return new ScenarioValue(ScenarioValueKind.Int, false, value, 0, null);
        }

        /// <summary>Creates a Float literal.</summary>
        /// <param name="value">The floating-point payload.</param>
        /// <returns>The literal.</returns>
        public static ScenarioValue FromFloat(double value)
        {
            return new ScenarioValue(ScenarioValueKind.Float, false, 0, value, null);
        }

        /// <summary>Creates a String literal.</summary>
        /// <param name="value">The string payload.</param>
        /// <returns>The literal.</returns>
        public static ScenarioValue FromString(string value)
        {
            return new ScenarioValue(ScenarioValueKind.String, false, 0, 0, value);
        }

        /// <summary>Invariant text of the literal, as written in a fixture.</summary>
        /// <returns>The literal as text.</returns>
        public override string ToString()
        {
            switch (Kind)
            {
                case ScenarioValueKind.Bool:
                    return BoolValue ? "true" : "false";
                case ScenarioValueKind.Int:
                    return IntValue.ToString(CultureInfo.InvariantCulture);
                case ScenarioValueKind.Float:
                    return FloatValue.ToString("R", CultureInfo.InvariantCulture);
                default:
                    return "\"" + StringValue + "\"";
            }
        }
    }
}
