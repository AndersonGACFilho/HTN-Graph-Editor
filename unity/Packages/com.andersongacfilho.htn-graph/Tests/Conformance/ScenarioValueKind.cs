namespace HtnGraph.Tests.Conformance
{
    /// <summary>Kind of a literal value in a scenario, mirroring the plugin's world value kinds.</summary>
    public enum ScenarioValueKind
    {
        /// <summary>A JSON boolean.</summary>
        Bool,

        /// <summary>A JSON number written without fraction or exponent.</summary>
        Int,

        /// <summary>A JSON number written with a fraction or an exponent.</summary>
        Float,

        /// <summary>A JSON string.</summary>
        String,
    }
}
