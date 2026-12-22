namespace HtnGraph.Native
{
    using System.Collections.Generic;
    using HtnGraph.Conditions;

    /// <summary>
    /// A constraint of a native domain's library, read from the native core: its name, whether it is
    /// free logic and where that lives, and its conditions.
    /// </summary>
    public readonly struct NativeConstraint
    {
        private readonly NativeDomain _domain;

        internal NativeConstraint(NativeDomain domain, int id, string name, bool isOpaque, string origin, IReadOnlyList<Condition> conditions)
        {
            _domain = domain;
            Id = id;
            Name = name;
            IsOpaque = isOpaque;
            Origin = origin;
            Conditions = conditions;
        }

        /// <summary>Constraint id in the domain's library.</summary>
        public int Id { get; }

        /// <summary>Name, trimmed.</summary>
        public string Name { get; }

        /// <summary>Whether the constraint is free logic, so its conditions are not visible as data.</summary>
        public bool IsOpaque { get; }

        /// <summary>Text of where the free logic lives ("lambda at Domain.cs:42", "class Game.LowHealth"); null for data.</summary>
        public string Origin { get; }

        /// <summary>Conditions in declaration order, as C# core conditions; empty for free logic.</summary>
        public IReadOnlyList<Condition> Conditions { get; }

        /// <summary>The native core's text of a condition ("Ammo &gt; 0").</summary>
        /// <param name="index">Index in <see cref="Conditions"/>.</param>
        /// <returns>The text.</returns>
        public string ConditionText(int index)
        {
            return _domain.ConditionText(Id, index);
        }

        /// <summary>The name.</summary>
        /// <returns>The name.</returns>
        public override string ToString()
        {
            return Name;
        }
    }
}
