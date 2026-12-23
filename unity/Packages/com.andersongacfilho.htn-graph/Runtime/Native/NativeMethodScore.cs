namespace HtnGraph.Native
{
    using HtnGraph.Planning;

    /// <summary>
    /// The score of one method for a <see cref="NativeDeclaredHeuristicStrategy"/>: a constant, a numeric
    /// key, or a C# core <see cref="MethodScore"/> run on a read-only view of the native state. Made by
    /// <see cref="NativeMethodScores"/>; immutable.
    /// </summary>
    public sealed class NativeMethodScore
    {
        internal NativeMethodScore(NativeMethodScoreKind kind, double value, string key, MethodScore score)
        {
            Kind = kind;
            Value = value;
            Key = key;
            Score = score;
        }

        /// <summary>How the score is computed.</summary>
        public NativeMethodScoreKind Kind { get; }

        /// <summary>The value of a constant score.</summary>
        public double Value { get; }

        /// <summary>The key of a key score; null otherwise.</summary>
        public string Key { get; }

        /// <summary>The delegate of a custom score; null otherwise.</summary>
        public MethodScore Score { get; }
    }
}
