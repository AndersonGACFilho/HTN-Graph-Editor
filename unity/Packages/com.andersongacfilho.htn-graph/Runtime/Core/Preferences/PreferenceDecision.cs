namespace HtnGraph.Preferences
{
    using HtnGraph.Cost;

    /// <summary>Result of evaluating a source: the weights and why.</summary>
    public readonly struct PreferenceDecision
    {
        /// <summary>Creates a decision.</summary>
        /// <param name="weights">The weights.</param>
        /// <param name="reason">Human-readable cause.</param>
        public PreferenceDecision(PreferenceWeights weights, string reason)
        {
            Weights = weights;
            Reason = reason;
        }

        /// <summary>The weights.</summary>
        public PreferenceWeights Weights { get; }

        /// <summary>Human-readable cause, such as the matching rule's name.</summary>
        public string Reason { get; }
    }
}
