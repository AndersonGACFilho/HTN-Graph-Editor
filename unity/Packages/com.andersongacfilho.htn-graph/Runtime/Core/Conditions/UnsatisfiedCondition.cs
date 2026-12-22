namespace HtnGraph.Conditions
{
    using System;
    using HtnGraph.World;

    /// <summary>A condition that failed, with the constraint it belongs to and what the state held.</summary>
    public readonly struct UnsatisfiedCondition
    {
        /// <summary>Creates a report entry.</summary>
        /// <param name="constraint">Constraint containing the condition.</param>
        /// <param name="condition">The condition that failed.</param>
        /// <param name="actual">Value the state held, or null when the key was absent.</param>
        /// <exception cref="ArgumentNullException">constraint or condition is null.</exception>
        public UnsatisfiedCondition(Constraint constraint, Condition condition, WorldValue? actual)
        {
            Constraint = constraint ?? throw new ArgumentNullException(nameof(constraint));
            Condition = condition ?? throw new ArgumentNullException(nameof(condition));
            Actual = actual;
        }

        /// <summary>Constraint containing the condition.</summary>
        public Constraint Constraint { get; }

        /// <summary>The condition that failed.</summary>
        public Condition Condition { get; }

        /// <summary>Value the state held, or null when the key was absent.</summary>
        public WorldValue? Actual { get; }

        /// <summary>Whether the condition failed because the key was absent.</summary>
        public bool IsKeyMissing => !Actual.HasValue;

        /// <summary>Text such as "Has Ammo: Ammo &gt; 0 (actual 0)" or "Has Ammo: Ammo &gt; 0 (missing)".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            var actual = Actual.HasValue ? "actual " + Condition.FormatValue(Actual.Value) : "missing";
            return Constraint.Name + ": " + Condition + " (" + actual + ")";
        }
    }
}
