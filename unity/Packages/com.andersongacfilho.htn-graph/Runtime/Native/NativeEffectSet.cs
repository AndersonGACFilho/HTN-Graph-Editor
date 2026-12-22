namespace HtnGraph.Native
{
    using System.Collections.Generic;
    using HtnGraph.Effects;

    /// <summary>
    /// An effect set of a native domain's library, read from the native core: its name and type,
    /// whether it is free logic and where that lives, and its effects.
    /// </summary>
    public readonly struct NativeEffectSet
    {
        private readonly NativeDomain _domain;

        internal NativeEffectSet(NativeDomain domain, int id, string name, EffectType type, bool isOpaque, string origin, IReadOnlyList<Effect> effects)
        {
            _domain = domain;
            Id = id;
            Name = name;
            Type = type;
            IsOpaque = isOpaque;
            Origin = origin;
            Effects = effects;
        }

        /// <summary>Effect set id in the domain's library.</summary>
        public int Id { get; }

        /// <summary>Name, trimmed.</summary>
        public string Name { get; }

        /// <summary>When the set applies.</summary>
        public EffectType Type { get; }

        /// <summary>Whether the set also applies at execution (Type is PlanAndExecute).</summary>
        public bool AppliesAtExecution => Type == EffectType.PlanAndExecute;

        /// <summary>Whether the set is free logic, so its effects are not visible as data.</summary>
        public bool IsOpaque { get; }

        /// <summary>Text of where the free logic lives; null for data.</summary>
        public string Origin { get; }

        /// <summary>Effects in application order, as C# core effects; empty for free logic.</summary>
        public IReadOnlyList<Effect> Effects { get; }

        /// <summary>The native core's text of an effect ("Ammo - 1 (default 10)").</summary>
        /// <param name="index">Index in <see cref="Effects"/>.</param>
        /// <returns>The text.</returns>
        public string EffectText(int index)
        {
            return _domain.EffectText(Id, index);
        }

        /// <summary>The name.</summary>
        /// <returns>The name.</returns>
        public override string ToString()
        {
            return Name;
        }
    }
}
