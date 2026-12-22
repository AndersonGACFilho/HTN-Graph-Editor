namespace HtnGraph.Preferences
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Globalization;
    using HtnGraph.Events;

    /// <summary>Named numeric signals from outside the blackboard, such as difficulty or a designer dial.</summary>
    public sealed class ExternalSignals : IReadOnlyDictionary<string, double>
    {
        private readonly Dictionary<string, double> _values = new Dictionary<string, double>(StringComparer.Ordinal);

        /// <summary>Raised with the signal name after a change.</summary>
        public HtnEvent<string> Changed { get; } = new HtnEvent<string>();

        /// <inheritdoc/>
        public int Count => _values.Count;

        /// <inheritdoc/>
        public IEnumerable<string> Keys => _values.Keys;

        /// <inheritdoc/>
        public IEnumerable<double> Values => _values.Values;

        /// <inheritdoc/>
        public double this[string key] => _values[key];

        /// <summary>Sets a signal; raises Changed when the value differs.</summary>
        /// <param name="name">The signal name.</param>
        /// <param name="value">The value.</param>
        /// <exception cref="ArgumentException">The name is blank, or the value is NaN or infinite.</exception>
        public void Set(string name, double value)
        {
            RequireName(name);
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentException("Signal '" + name + "' must be finite, got " + value.ToString("R", CultureInfo.InvariantCulture) + ".", nameof(value));
            }

            if (_values.TryGetValue(name, out var current) && current.Equals(value))
            {
                return;
            }

            _values[name] = value;
            Changed.Invoke(name);
        }

        /// <summary>Removes a signal; raises Changed when it existed.</summary>
        /// <param name="name">The signal name.</param>
        /// <returns>Whether it existed.</returns>
        public bool Remove(string name)
        {
            RequireName(name);
            if (!_values.Remove(name))
            {
                return false;
            }

            Changed.Invoke(name);
            return true;
        }

        /// <inheritdoc/>
        public bool ContainsKey(string key)
        {
            return key != null && _values.ContainsKey(key);
        }

        /// <inheritdoc/>
        public bool TryGetValue(string key, out double value)
        {
            if (key == null)
            {
                value = 0;
                return false;
            }

            return _values.TryGetValue(key, out value);
        }

        /// <inheritdoc/>
        public IEnumerator<KeyValuePair<string, double>> GetEnumerator()
        {
            return _values.GetEnumerator();
        }

        /// <inheritdoc/>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        private static void RequireName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("A signal requires a name.", nameof(name));
            }
        }
    }
}
