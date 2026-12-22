namespace HtnGraph.Cost
{
    /// <summary>A preference that never changes.</summary>
    public sealed class FixedPreference : ICurrentPreference
    {
        /// <summary>Creates the preference.</summary>
        /// <param name="weights">The weights.</param>
        public FixedPreference(PreferenceWeights weights)
        {
            Weights = weights;
        }

        /// <inheritdoc/>
        public PreferenceWeights Weights { get; }
    }
}
