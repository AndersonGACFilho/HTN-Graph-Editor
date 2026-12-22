namespace HtnGraph.Preferences
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Globalization;
    using System.Linq;
    using HtnGraph.Cost;

    /// <summary>Raw weights by objective name; resolved against an objective set into normalized weights.</summary>
    public sealed class PreferenceProfile
    {
        private readonly KeyValuePair<string, double>[] _entries;

        /// <summary>Creates a profile.</summary>
        /// <param name="name">Display name, such as "Cautious".</param>
        /// <param name="weightsByObjective">Raw weight per objective name.</param>
        /// <exception cref="ArgumentException">Empty name, empty map, a negative or non-finite weight, or all weights zero.</exception>
        public PreferenceProfile(string name, IReadOnlyDictionary<string, double> weightsByObjective)
        {
            if (string.IsNullOrWhiteSpace(name) || weightsByObjective == null || weightsByObjective.Count == 0)
            {
                throw new ArgumentException("A preference profile requires a name and at least one weight.");
            }

            Name = name;
            _entries = weightsByObjective.ToArray();
            foreach (var entry in _entries)
            {
                if (double.IsNaN(entry.Value) || double.IsInfinity(entry.Value) || entry.Value < 0)
                {
                    throw new ArgumentException("Profile '" + name + "' gives '" + entry.Key + "' the invalid weight "
                        + entry.Value.ToString("R", CultureInfo.InvariantCulture) + ".");
                }
            }

            if (_entries.All(entry => entry.Value == 0))
            {
                throw new ArgumentException("Profile '" + name + "' gives zero weight to every objective in the set.");
            }

            WeightsByObjective = new ReadOnlyDictionary<string, double>(_entries.ToDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal));
        }

        /// <summary>Display name, such as "Cautious".</summary>
        public string Name { get; }

        /// <summary>Raw weight per objective name.</summary>
        public IReadOnlyDictionary<string, double> WeightsByObjective { get; }

        /// <summary>Normalized weights in the set's order; objectives absent from the profile get 0.</summary>
        /// <param name="objectives">The objective set.</param>
        /// <returns>The weights.</returns>
        /// <exception cref="ArgumentNullException">objectives is null.</exception>
        /// <exception cref="ArgumentException">The profile names an objective the set does not have, or every resolved weight is 0.</exception>
        public PreferenceWeights Resolve(ObjectiveSet objectives)
        {
            if (objectives == null)
            {
                throw new ArgumentNullException(nameof(objectives));
            }

            var raw = new double[objectives.Count];
            foreach (var entry in _entries)
            {
                var index = objectives.IndexOf(entry.Key);
                if (index < 0)
                {
                    throw new ArgumentException("Profile '" + Name + "' names unknown objective '" + entry.Key + "'; known: "
                        + string.Join(", ", objectives.Names) + ".");
                }

                raw[index] = entry.Value;
            }

            if (raw.All(weight => weight == 0))
            {
                throw new ArgumentException("Profile '" + Name + "' gives zero weight to every objective in the set.");
            }

            return PreferenceWeights.Normalize(raw);
        }
    }
}
