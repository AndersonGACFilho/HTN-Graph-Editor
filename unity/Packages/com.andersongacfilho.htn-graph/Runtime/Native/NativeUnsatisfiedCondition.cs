namespace HtnGraph.Native
{
    using HtnGraph.World;

    /// <summary>
    /// One entry of a native unsatisfied-condition report (the equivalent of
    /// <c>UnsatisfiedCondition</c>): a condition that failed, or a free-logic constraint that did not hold.
    /// </summary>
    public readonly struct NativeUnsatisfiedCondition
    {
        internal NativeUnsatisfiedCondition(int constraint, int condition, string key, WorldValue? actual, string text)
        {
            Constraint = constraint;
            Condition = condition;
            Key = key;
            Actual = actual;
            Text = text;
        }

        /// <summary>Id of the constraint the entry belongs to.</summary>
        public int Constraint { get; }

        /// <summary>Index of the failed condition in the constraint; -1 for free logic.</summary>
        public int Condition { get; }

        /// <summary>Key of the failed condition; null for free logic.</summary>
        public string Key { get; }

        /// <summary>Value the state held, or null when the key was absent (or for free logic).</summary>
        public WorldValue? Actual { get; }

        /// <summary>Whether the entry reports a failed free-logic constraint (no condition, no key).</summary>
        public bool IsOpaque => Condition < 0;

        /// <summary>Whether the condition failed because the key was absent.</summary>
        public bool IsKeyMissing => !IsOpaque && !Actual.HasValue;

        /// <summary>The native core's text, as <c>UnsatisfiedCondition.ToString</c> words it.</summary>
        public string Text { get; }

        /// <summary>The native core's text.</summary>
        /// <returns><see cref="Text"/>.</returns>
        public override string ToString()
        {
            return Text;
        }
    }
}
