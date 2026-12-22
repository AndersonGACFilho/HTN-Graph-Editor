namespace HtnGraph.Tests.Conformance
{
    /// <summary>A declared score of one method for the declared heuristic strategy.</summary>
    public sealed class ScenarioScore
    {
        /// <summary>Creates the value with every field.</summary>
        /// <param name="methodId">Method ID the score belongs to.</param>
        /// <param name="constant">Constant score, when the score ignores the state.</param>
        /// <param name="stateKey">State key whose numeric value is the score, when the score reads the state.</param>
        public ScenarioScore(string methodId, double? constant, string stateKey)
        {
            MethodId = methodId;
            Constant = constant;
            StateKey = stateKey;
        }

        /// <summary>Method ID the score belongs to.</summary>
        public string MethodId { get; }

        /// <summary>Constant score, when the score ignores the state.</summary>
        public double? Constant { get; }

        /// <summary>State key whose numeric value is the score, when the score reads the state.</summary>
        public string StateKey { get; }
    }
}
