namespace HtnGraph.Effects
{
    using System;
    using HtnGraph.World;

    /// <summary>Base of a free-logic effect set written as a class (form 6); changes only the world state it receives.</summary>
    public abstract class EffectBase
    {
        /// <summary>Name shown in the graph and in logs; read once when the instance is wrapped.</summary>
        public abstract string Name { get; }

        /// <summary>When the effect set applies; read once when the instance is wrapped.</summary>
        public abstract EffectType Type { get; }

        /// <summary>Changes the state, only through WorldState.Set.</summary>
        /// <param name="state">The simulated state or the blackboard.</param>
        public abstract void Apply(WorldState state);

        /// <summary>Same runtime type, Name (ordinal) and Type; override with GetHashCode when the subclass has configuration fields.</summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>Whether both are the same effect set.</returns>
        public override bool Equals(object obj)
        {
            return obj is EffectBase other && other.GetType() == GetType() && string.Equals(other.Name, Name, StringComparison.Ordinal) && other.Type == Type;
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                return (((GetType().GetHashCode() * 397) ^ (Name != null ? StringComparer.Ordinal.GetHashCode(Name) : 0)) * 397) ^ (int)Type;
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
