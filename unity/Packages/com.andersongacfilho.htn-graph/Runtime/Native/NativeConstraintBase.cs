namespace HtnGraph.Native
{
    using System;

    /// <summary>
    /// Base of a free-logic constraint written as a class for the native core (the equivalent of
    /// <c>ConstraintBase</c>, form 6); reads only the state it receives. Register it with
    /// <see cref="NativeDomain.AddConstraintClass"/>.
    /// </summary>
    public abstract class NativeConstraintBase
    {
        private const int HashMultiplier = 397;

        /// <summary>Name shown in the graph, on wires and in logs; read once when the instance is registered.</summary>
        public abstract string Name { get; }

        /// <summary>Whether the constraint holds in the state; must only read it.</summary>
        /// <param name="state">The evaluated state, valid during the call only.</param>
        /// <returns>Whether the constraint holds.</returns>
        public abstract bool IsSatisfied(NativeStateView state);

        /// <summary>Same runtime type and same Name (ordinal), as <c>ConstraintBase</c>; override with GetHashCode when the subclass has configuration fields.</summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>Whether both are the same constraint.</returns>
        public override bool Equals(object obj)
        {
            return obj is NativeConstraintBase other && other.GetType() == GetType() && string.Equals(other.Name, Name, StringComparison.Ordinal);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                return (GetType().GetHashCode() * HashMultiplier) ^ (Name != null ? StringComparer.Ordinal.GetHashCode(Name) : 0);
            }
        }
    }
}
