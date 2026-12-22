namespace HtnGraph.Effects
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using HtnGraph.World;

    /// <summary>Immutable named group of effects applied in order.</summary>
    public sealed class EffectSet : IEquatable<EffectSet>
    {
        private readonly Effect[] _effects;

        /// <summary>Creates an effect set.</summary>
        /// <param name="name">Free-text name; trimmed.</param>
        /// <param name="type">When the set applies.</param>
        /// <param name="effects">Effects in application order.</param>
        /// <exception cref="ArgumentException">name is null, empty or whitespace.</exception>
        /// <exception cref="ArgumentOutOfRangeException">type is not defined.</exception>
        /// <exception cref="ArgumentNullException">effects or one of its elements is null.</exception>
        public EffectSet(string name, EffectType type, params Effect[] effects)
            : this(name, type, (IEnumerable<Effect>)effects)
        {
        }

        /// <summary>Creates an effect set.</summary>
        /// <param name="name">Free-text name; trimmed.</param>
        /// <param name="type">When the set applies.</param>
        /// <param name="effects">Effects in application order.</param>
        /// <exception cref="ArgumentException">name is null, empty or whitespace.</exception>
        /// <exception cref="ArgumentOutOfRangeException">type is not defined.</exception>
        /// <exception cref="ArgumentNullException">effects or one of its elements is null.</exception>
        public EffectSet(string name, EffectType type, IEnumerable<Effect> effects)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Effect set name must not be empty", nameof(name));
            }

            if (type != EffectType.PlanOnly && type != EffectType.PlanAndExecute)
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, "Invalid effect type");
            }

            if (effects == null)
            {
                throw new ArgumentNullException(nameof(effects));
            }

            var list = new List<Effect>();
            foreach (var effect in effects)
            {
                list.Add(effect ?? throw new ArgumentNullException(nameof(effects), "An effect is null"));
            }

            Name = name.Trim();
            Type = type;
            _effects = list.ToArray();
            Effects = new ReadOnlyCollection<Effect>(_effects);
        }

        /// <summary>Name, trimmed; identifies the set in libraries, the graph and logs.</summary>
        public string Name { get; }

        /// <summary>When the set applies.</summary>
        public EffectType Type { get; }

        /// <summary>Effects in application order.</summary>
        public IReadOnlyList<Effect> Effects { get; }

        /// <summary>Whether the set also applies to the blackboard at execution (Type is PlanAndExecute).</summary>
        public bool AppliesAtExecution => Type == EffectType.PlanAndExecute;

        /// <summary>Creates an effect set whose effects are declared through a builder.</summary>
        /// <param name="name">Free-text name; trimmed.</param>
        /// <param name="type">When the set applies.</param>
        /// <param name="define">Called once with a new builder.</param>
        /// <returns>The effect set.</returns>
        /// <exception cref="ArgumentNullException">define is null.</exception>
        public static EffectSet Named(string name, EffectType type, Action<EffectListBuilder> define)
        {
            if (define == null)
            {
                throw new ArgumentNullException(nameof(define));
            }

            var builder = new EffectListBuilder();
            define(builder);
            return new EffectSet(name, type, builder.ToList());
        }

        /// <summary>
        /// Applies every effect in order; not atomic: effects before a failing one stay written.
        /// </summary>
        /// <param name="state">The state to change.</param>
        /// <exception cref="ArgumentNullException">state is null.</exception>
        public void Apply(WorldState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            for (var i = 0; i < _effects.Length; i++)
            {
                _effects[i].Apply(state);
            }
        }

        /// <summary>Same name (ordinal), type and equal effects in the same order.</summary>
        /// <param name="other">The set to compare with.</param>
        /// <returns>Whether both sets are the same.</returns>
        public bool Equals(EffectSet other)
        {
            if (other == null
                || !string.Equals(Name, other.Name, StringComparison.Ordinal)
                || Type != other.Type
                || _effects.Length != other._effects.Length)
            {
                return false;
            }

            for (var i = 0; i < _effects.Length; i++)
            {
                if (!_effects[i].Equals(other._effects[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return Equals(obj as EffectSet);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                var hash = (StringComparer.Ordinal.GetHashCode(Name) * 397) ^ (int)Type;
                foreach (var effect in _effects)
                {
                    hash = (hash * 397) ^ effect.GetHashCode();
                }

                return hash;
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
