namespace HtnGraph.Native
{
    using System.Collections.Generic;

    /// <summary>A primitive of a native domain, read from the native core.</summary>
    public readonly struct NativePrimitive
    {
        internal NativePrimitive(int index, string id, string name, string actionId, IReadOnlyList<int> preconditions, IReadOnlyList<int> effectSets)
        {
            Index = index;
            Id = id;
            Name = name;
            ActionId = actionId;
            Preconditions = preconditions;
            EffectSets = effectSets;
        }

        /// <summary>Index among the domain's primitives.</summary>
        public int Index { get; }

        /// <summary>Stable task ID.</summary>
        public string Id { get; }

        /// <summary>Display name.</summary>
        public string Name { get; }

        /// <summary>Stable action ID, or null when none is bound.</summary>
        public string ActionId { get; }

        /// <summary>Constraint ids of the preconditions.</summary>
        public IReadOnlyList<int> Preconditions { get; }

        /// <summary>Effect set ids, in application order.</summary>
        public IReadOnlyList<int> EffectSets { get; }

        /// <summary>"Primitive(id)".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return "Primitive(" + Id + ")";
        }
    }
}
