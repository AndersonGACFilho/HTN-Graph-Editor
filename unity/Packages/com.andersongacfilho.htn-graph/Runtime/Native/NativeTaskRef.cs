namespace HtnGraph.Native
{
    using System;

    /// <summary>A primitive or a compound of a native domain, by index.</summary>
    public readonly struct NativeTaskRef : IEquatable<NativeTaskRef>
    {
        private NativeTaskRef(bool isCompound, int index)
        {
            IsCompound = isCompound;
            Index = index;
        }

        /// <summary>Whether the task is a compound (otherwise a primitive).</summary>
        public bool IsCompound { get; }

        /// <summary>Index among the domain's compounds or primitives.</summary>
        public int Index { get; }

        /// <summary>The primitive at <paramref name="index"/>.</summary>
        /// <param name="index">Primitive index.</param>
        /// <returns>The reference.</returns>
        public static NativeTaskRef Primitive(int index)
        {
            return new NativeTaskRef(false, index);
        }

        /// <summary>The compound at <paramref name="index"/>.</summary>
        /// <param name="index">Compound index.</param>
        /// <returns>The reference.</returns>
        public static NativeTaskRef Compound(int index)
        {
            return new NativeTaskRef(true, index);
        }

        /// <summary>Same kind and index.</summary>
        /// <param name="other">The other reference.</param>
        /// <returns>Whether both name the same task.</returns>
        public bool Equals(NativeTaskRef other)
        {
            return IsCompound == other.IsCompound && Index == other.Index;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return obj is NativeTaskRef other && Equals(other);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            return IsCompound ? ~Index : Index;
        }

        /// <summary>"Compound(2)" or "Primitive(0)".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return (IsCompound ? "Compound(" : "Primitive(") + Index + ")";
        }

        internal HtnNativeTaskRef ToNative()
        {
            return new HtnNativeTaskRef { Kind = IsCompound ? 1 : 0, Index = Index };
        }
    }
}
