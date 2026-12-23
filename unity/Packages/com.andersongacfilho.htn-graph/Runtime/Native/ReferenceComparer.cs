namespace HtnGraph.Native
{
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;

    /// <summary>Compares objects by reference (the identity of a C# core constraint or effect set).</summary>
    /// <typeparam name="T">The object type.</typeparam>
    internal sealed class ReferenceComparer<T> : IEqualityComparer<T>
        where T : class
    {
        /// <summary>The comparer.</summary>
        public static readonly ReferenceComparer<T> Instance = new ReferenceComparer<T>();

        public bool Equals(T x, T y)
        {
            return ReferenceEquals(x, y);
        }

        public int GetHashCode(T obj)
        {
            return RuntimeHelpers.GetHashCode(obj);
        }
    }
}
