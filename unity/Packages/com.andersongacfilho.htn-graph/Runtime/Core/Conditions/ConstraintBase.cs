namespace HtnGraph.Conditions
{
    using System;
    using HtnGraph.World;

    /// <summary>Base of a free-logic constraint written as a class (form 6); reads only the world state it receives.</summary>
    public abstract class ConstraintBase
    {
        /// <summary>Name shown in the graph, on wires and in logs; read once when the instance is wrapped.</summary>
        public abstract string Name { get; }

        /// <summary>Whether the constraint holds in the state; must only read it.</summary>
        /// <param name="state">The simulated or current world state.</param>
        /// <returns>Whether the constraint holds.</returns>
        public abstract bool IsSatisfied(IReadOnlyWorldState state);

        /// <summary>Same runtime type and same Name (ordinal); override with GetHashCode when the subclass has configuration fields.</summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>Whether both are the same constraint.</returns>
        public override bool Equals(object obj)
        {
            return obj is ConstraintBase other && other.GetType() == GetType() && string.Equals(other.Name, Name, StringComparison.Ordinal);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                return (GetType().GetHashCode() * 397) ^ (Name != null ? StringComparer.Ordinal.GetHashCode(Name) : 0);
            }
        }

        /// <summary>The name.</summary>
        /// <returns>The name.</returns>
        public override string ToString()
        {
            return Name;
        }
    }
}
