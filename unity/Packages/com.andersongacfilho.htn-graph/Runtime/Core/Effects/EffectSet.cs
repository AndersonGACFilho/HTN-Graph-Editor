namespace HtnGraph.Effects
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Runtime.CompilerServices;
    using HtnGraph.World;

    /// <summary>Immutable named group of effects applied in order, or a named piece of free logic (forms 5 and 6).</summary>
    public sealed class EffectSet : IEquatable<EffectSet>
    {
        private readonly Effect[] _effects;
        private readonly Action<WorldState> _apply;
        private readonly EffectBase _logic;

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

        private EffectSet(string name, EffectType type, Action<WorldState> apply, EffectBase logic, FreeLogicOrigin origin)
        {
            Name = name.Trim();
            Type = type;
            _effects = Array.Empty<Effect>();
            Effects = new ReadOnlyCollection<Effect>(_effects);
            _apply = apply;
            _logic = logic;
            Origin = origin;
        }

        /// <summary>Name, trimmed; identifies the set in libraries, the graph and logs.</summary>
        public string Name { get; }

        /// <summary>When the set applies.</summary>
        public EffectType Type { get; }

        /// <summary>Effects in application order; empty for free logic.</summary>
        public IReadOnlyList<Effect> Effects { get; }

        /// <summary>Whether the set is free logic, so its effects are not visible as data.</summary>
        public bool IsOpaque => Origin != null;

        /// <summary>Where the free logic lives; null for a data effect set.</summary>
        public FreeLogicOrigin Origin { get; }

        /// <summary>Whether the set also applies to the blackboard at execution (Type is PlanAndExecute).</summary>
        public bool AppliesAtExecution => Type == EffectType.PlanAndExecute;

        /// <summary>Creates a free-logic effect set from a lambda (form 5), capturing where it was written.</summary>
        /// <param name="name">Free-text name; trimmed.</param>
        /// <param name="type">When the set applies.</param>
        /// <param name="apply">Changes the state it receives through WorldState.Set; must not open or close trials.</param>
        /// <param name="sourceFile">Filled by the compiler with the caller's file.</param>
        /// <param name="sourceLine">Filled by the compiler with the caller's line.</param>
        /// <returns>The effect set.</returns>
        /// <exception cref="ArgumentException">name is null, empty or whitespace.</exception>
        /// <exception cref="ArgumentOutOfRangeException">type is not defined.</exception>
        /// <exception cref="ArgumentNullException">apply is null.</exception>
        public static EffectSet Custom(
            string name, EffectType type, Action<WorldState> apply, [CallerFilePath] string sourceFile = "", [CallerLineNumber] int sourceLine = 0)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Effect set name must not be empty", nameof(name));
            }

            RequireType(type);
            return new EffectSet(name, type, apply ?? throw new ArgumentNullException(nameof(apply)), null, FreeLogicOrigin.ForLambda(sourceFile, sourceLine));
        }

        /// <summary>Wraps an EffectBase instance (form 6); name and type are read from it once.</summary>
        /// <param name="logic">The instance.</param>
        /// <returns>The effect set.</returns>
        /// <exception cref="ArgumentNullException">logic is null.</exception>
        /// <exception cref="ArgumentException">logic.Name is null, empty or whitespace.</exception>
        /// <exception cref="ArgumentOutOfRangeException">logic.Type is not defined.</exception>
        public static EffectSet FromClass(EffectBase logic)
        {
            if (logic == null)
            {
                throw new ArgumentNullException(nameof(logic));
            }

            var name = logic.Name;
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Effect set class '" + logic.GetType().FullName + "' has an empty Name", nameof(logic));
            }

            var type = logic.Type;
            RequireType(type);
            return new EffectSet(name, type, null, logic, FreeLogicOrigin.ForClass(logic.GetType()));
        }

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

            if (Origin != null)
            {
                ApplyFreeLogic(state);
                return;
            }

            for (var i = 0; i < _effects.Length; i++)
            {
                _effects[i].Apply(state);
            }
        }

        /// <summary>
        /// Same name (ordinal), type and equal effects in the same order; for free logic, same name, type, origin and the
        /// same delegate (lambda) or equal instances (class). Free logic never equals data.
        /// </summary>
        /// <param name="other">The set to compare with.</param>
        /// <returns>Whether both sets are the same.</returns>
        public bool Equals(EffectSet other)
        {
            if (other == null
                || !string.Equals(Name, other.Name, StringComparison.Ordinal)
                || Type != other.Type
                || IsOpaque != other.IsOpaque
                || _effects.Length != other._effects.Length)
            {
                return false;
            }

            if (IsOpaque)
            {
                return Origin.Equals(other.Origin) && (_apply != null ? _apply.Equals(other._apply) : _logic.Equals(other._logic));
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
                if (IsOpaque)
                {
                    hash = (hash * 397) ^ (int)Origin.Kind;
                    return Origin.LogicType != null ? (hash * 397) ^ Origin.LogicType.GetHashCode() : hash;
                }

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

        /// <summary>Copy under another name with the same effects or the same free logic and origin (used by Include).</summary>
        /// <param name="name">The new name.</param>
        /// <returns>The copy.</returns>
        internal EffectSet WithName(string name)
        {
            return IsOpaque ? new EffectSet(name, Type, _apply, _logic, Origin) : new EffectSet(name, Type, _effects);
        }

        private static void RequireType(EffectType type)
        {
            if (type != EffectType.PlanOnly && type != EffectType.PlanAndExecute)
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, "Invalid effect type");
            }
        }

        private void ApplyFreeLogic(WorldState state)
        {
            var before = state.TrialDepth;
            if (_apply != null)
            {
                _apply(state);
            }
            else
            {
                _logic.Apply(state);
            }

            var after = state.TrialDepth;
            if (after != before)
            {
                throw new InvalidOperationException("Free-logic effect set '" + Name + "' (" + Origin + ") changed the trial depth from " + before + " to " + after + "; effects must not open or close trials.");
            }
        }
    }
}
