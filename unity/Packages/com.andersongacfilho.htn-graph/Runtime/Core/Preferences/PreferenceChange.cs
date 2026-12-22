namespace HtnGraph.Preferences
{
    using HtnGraph.Cost;

    /// <summary>A change of an agent's preference.</summary>
    public readonly struct PreferenceChange
    {
        internal PreferenceChange(PreferenceWeights previous, PreferenceWeights current, string sourceName, string reason)
        {
            Previous = previous;
            Current = current;
            SourceName = sourceName;
            Reason = reason;
        }

        /// <summary>Weights before the change.</summary>
        public PreferenceWeights Previous { get; }

        /// <summary>Weights after the change.</summary>
        public PreferenceWeights Current { get; }

        /// <summary>Name of the source that produced the change.</summary>
        public string SourceName { get; }

        /// <summary>Reason given by the source.</summary>
        public string Reason { get; }
    }
}
