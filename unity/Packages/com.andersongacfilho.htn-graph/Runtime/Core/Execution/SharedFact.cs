namespace HtnGraph.Execution
{
    using System;
    using HtnGraph.World;

    /// <summary>A fact published to every agent listening on a channel.</summary>
    public readonly struct SharedFact : IEquatable<SharedFact>
    {
        /// <summary>Creates a fact.</summary>
        /// <param name="key">World-state key the fact writes.</param>
        /// <param name="value">Value written.</param>
        /// <exception cref="ArgumentNullException"><paramref name="key"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="key"/> is blank.</exception>
        public SharedFact(string key, WorldValue value)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Key must not be blank", nameof(key));
            }

            Key = key;
            Value = value;
        }

        /// <summary>World-state key the fact writes.</summary>
        public string Key { get; }

        /// <summary>Value written.</summary>
        public WorldValue Value { get; }

        /// <summary>Same key (ordinal) and equal value.</summary>
        /// <param name="other">The other fact.</param>
        /// <returns>Whether both are equal.</returns>
        public bool Equals(SharedFact other)
        {
            return string.Equals(Key, other.Key, StringComparison.Ordinal) && Value.Equals(other.Value);
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return obj is SharedFact other && Equals(other);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                return ((Key == null ? 0 : StringComparer.Ordinal.GetHashCode(Key)) * 397) ^ Value.GetHashCode();
            }
        }

        /// <summary>Text "key = value".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return Key + " = " + Value;
        }
    }
}
