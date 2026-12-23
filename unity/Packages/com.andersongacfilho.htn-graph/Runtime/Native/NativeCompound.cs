namespace HtnGraph.Native
{
    using System.Collections.Generic;

    /// <summary>A compound of a native domain, read from the native core.</summary>
    public readonly struct NativeCompound
    {
        internal NativeCompound(int index, string id, string name, bool isBehavior, IReadOnlyList<int> methods)
        {
            Index = index;
            Id = id;
            Name = name;
            IsBehavior = isBehavior;
            Methods = methods;
        }

        /// <summary>Index among the domain's compounds.</summary>
        public int Index { get; }

        /// <summary>Stable task ID.</summary>
        public string Id { get; }

        /// <summary>Display name.</summary>
        public string Name { get; }

        /// <summary>Behavior tag.</summary>
        public bool IsBehavior { get; }

        /// <summary>Method indices in port order.</summary>
        public IReadOnlyList<int> Methods { get; }

        /// <summary>"Compound(id)".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return "Compound(" + Id + ")";
        }
    }
}
