namespace HtnGraph.Conditions
{
    using System;
    using HtnGraph.World;

    /// <summary>A condition that failed, with the constraint it belongs to and what the state held.</summary>
    public readonly struct UnsatisfiedCondition
    {
        /// <summary>Creates a report entry; condition is null only for a free-logic constraint.</summary>
        /// <param name="constraint">Constraint containing the condition.</param>
        /// <param name="condition">The condition that failed; null when the constraint is free logic.</param>
        /// <param name="actual">Value the state held, or null when the key was absent.</param>
        /// <exception cref="ArgumentNullException">constraint is null, or condition is null for a data constraint.</exception>
        public UnsatisfiedCondition(Constraint constraint, Condition condition, WorldValue? actual)
        {
            Constraint = constraint ?? throw new ArgumentNullException(nameof(constraint));
            Condition = condition ?? (constraint.IsOpaque ? (Condition)null : throw new ArgumentNullException(nameof(condition)));
            Actual = actual;
        }

        /// <summary>Constraint containing the condition.</summary>
        public Constraint Constraint { get; }

        /// <summary>The condition that failed; null when the constraint is free logic.</summary>
        public Condition Condition { get; }

        /// <summary>Whether the entry reports a failed free-logic constraint (no condition, no key).</summary>
        public bool IsOpaque => Condition == null;

        /// <summary>Value the state held, or null when the key was absent.</summary>
        public WorldValue? Actual { get; }

        /// <summary>Whether the condition failed because the key was absent.</summary>
        public bool IsKeyMissing => !IsOpaque && !Actual.HasValue;

        /// <summary>
        /// Text such as "Has Ammo: Ammo &gt; 0 (actual 0)", "Has Ammo: Ammo &gt; 0 (missing)" or, for free logic,
        /// "Has A or B: free logic not satisfied (lambda at Domain.cs:42)".
        /// </summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            if (IsOpaque)
            {
                return Constraint.Name + ": free logic not satisfied (" + Constraint.Origin + ")";
            }

            var actual = Actual.HasValue ? "actual " + Condition.FormatValue(Actual.Value) : "missing";
            return Constraint.Name + ": " + Condition + " (" + actual + ")";
        }
    }
}
