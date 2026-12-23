namespace HtnGraph.Native
{
    using System.Collections.Generic;

    /// <summary>A method of a native domain, read from the native core.</summary>
    public readonly struct NativeMethod
    {
        internal NativeMethod(
            int index, string id, string name, int compound, IReadOnlyList<int> preconditions, IReadOnlyList<int> invariants, IReadOnlyList<NativeTaskRef> subtasks)
        {
            Index = index;
            Id = id;
            Name = name;
            Compound = compound;
            Preconditions = preconditions;
            Invariants = invariants;
            Subtasks = subtasks;
        }

        /// <summary>Index among the domain's methods.</summary>
        public int Index { get; }

        /// <summary>Stable method ID.</summary>
        public string Id { get; }

        /// <summary>Display name.</summary>
        public string Name { get; }

        /// <summary>Index of the compound whose methods include it.</summary>
        public int Compound { get; }

        /// <summary>Constraint ids of the preconditions.</summary>
        public IReadOnlyList<int> Preconditions { get; }

        /// <summary>Constraint ids of the invariants.</summary>
        public IReadOnlyList<int> Invariants { get; }

        /// <summary>Subtasks in port order.</summary>
        public IReadOnlyList<NativeTaskRef> Subtasks { get; }

        /// <summary>"Method(id)".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return "Method(" + Id + ")";
        }
    }
}
