namespace HtnGraph.Effects
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;

    /// <summary>Immutable set of effect sets addressable by name.</summary>
    public sealed class EffectLibrary
    {
        private readonly Dictionary<string, EffectSet> _byName;

        /// <summary>Creates a library; names must be unique.</summary>
        /// <param name="effectSets">The effect sets, in the order to keep.</param>
        /// <exception cref="ArgumentException">Two sets share a name.</exception>
        /// <exception cref="ArgumentNullException">effectSets or an element is null.</exception>
        public EffectLibrary(IEnumerable<EffectSet> effectSets)
        {
            if (effectSets == null)
            {
                throw new ArgumentNullException(nameof(effectSets));
            }

            _byName = new Dictionary<string, EffectSet>(StringComparer.Ordinal);
            var ordered = new List<EffectSet>();
            foreach (var effectSet in effectSets)
            {
                if (effectSet == null)
                {
                    throw new ArgumentNullException(nameof(effectSets), "An effect set is null");
                }

                if (_byName.ContainsKey(effectSet.Name))
                {
                    throw new ArgumentException("Duplicate effect set name '" + effectSet.Name + "'", nameof(effectSets));
                }

                _byName.Add(effectSet.Name, effectSet);
                ordered.Add(effectSet);
            }

            EffectSets = new ReadOnlyCollection<EffectSet>(ordered);
        }

        /// <summary>A library with no effect set.</summary>
        public static EffectLibrary Empty { get; } = new EffectLibrary(Array.Empty<EffectSet>());

        /// <summary>Effect sets in the order given.</summary>
        public IReadOnlyList<EffectSet> EffectSets { get; }

        /// <summary>Number of effect sets.</summary>
        public int Count => EffectSets.Count;

        /// <summary>Whether a set has this name (ordinal).</summary>
        /// <param name="name">The name.</param>
        /// <returns>Whether the library has it.</returns>
        /// <exception cref="ArgumentNullException">name is null.</exception>
        public bool Contains(string name)
        {
            return _byName.ContainsKey(name ?? throw new ArgumentNullException(nameof(name)));
        }

        /// <summary>Finds a set by name.</summary>
        /// <param name="name">The name.</param>
        /// <param name="effectSet">The set, or null when absent.</param>
        /// <returns>Whether the library has it.</returns>
        /// <exception cref="ArgumentNullException">name is null.</exception>
        public bool TryGet(string name, out EffectSet effectSet)
        {
            return _byName.TryGetValue(name ?? throw new ArgumentNullException(nameof(name)), out effectSet);
        }

        /// <summary>Gets a set by name.</summary>
        /// <param name="name">The name.</param>
        /// <returns>The set.</returns>
        /// <exception cref="ArgumentNullException">name is null.</exception>
        /// <exception cref="KeyNotFoundException">No set has this name.</exception>
        public EffectSet Get(string name)
        {
            if (!TryGet(name, out var effectSet))
            {
                throw new KeyNotFoundException("No effect set named '" + name + "'");
            }

            return effectSet;
        }
    }
}
