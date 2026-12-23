namespace HtnGraph.Native
{
    using System;
    using HtnGraph.Effects;

    /// <summary>
    /// Base of a free-logic effect set written as a class for the native core (the equivalent of
    /// <c>EffectBase</c>, form 6); changes only the state it receives. Register it with
    /// <see cref="NativeDomain.AddEffectSetClass"/>.
    /// </summary>
    public abstract class NativeEffectBase
    {
        private const int HashMultiplier = 397;

        /// <summary>Name shown in the graph and in logs; read once when the instance is registered.</summary>
        public abstract string Name { get; }

        /// <summary>When the effect set applies; read once when the instance is registered.</summary>
        public abstract EffectType Type { get; }

        /// <summary>Changes the state through the writer; must not open or close trials.</summary>
        /// <param name="state">The state to change, valid during the call only.</param>
        public abstract void Apply(NativeStateWriter state);

        /// <summary>Same runtime type, Name (ordinal) and Type, as <c>EffectBase</c>; override with GetHashCode when the subclass has configuration fields.</summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>Whether both are the same effect set.</returns>
        public override bool Equals(object obj)
        {
            return obj is NativeEffectBase other && other.GetType() == GetType() && string.Equals(other.Name, Name, StringComparison.Ordinal) && other.Type == Type;
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                return (((GetType().GetHashCode() * HashMultiplier) ^ (Name != null ? StringComparer.Ordinal.GetHashCode(Name) : 0)) * HashMultiplier) ^ (int)Type;
            }
        }
    }
}
