namespace HtnGraph.Cost
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>Immutable preference over objectives: non-negative components that sum to 1.</summary>
    public readonly struct PreferenceWeights : IEquatable<PreferenceWeights>
    {
        /// <summary>Tolerance used to check that normalized weights sum to 1.</summary>
        public const double SumTolerance = 1e-9;

        private readonly double[] _components;

        private PreferenceWeights(double[] components)
        {
            _components = components;
        }

        /// <summary>Number of components; 0 for the default value.</summary>
        public int Count => _components?.Length ?? 0;

        /// <summary>Component <paramref name="index"/>.</summary>
        /// <param name="index">The index.</param>
        public double this[int index]
        {
            get
            {
                if (index < 0 || index >= Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                return _components[index];
            }
        }

        /// <summary>Divides non-negative raw weights by their sum (summed left to right).</summary>
        /// <param name="raw">The raw weights.</param>
        /// <returns>The normalized weights.</returns>
        /// <exception cref="ArgumentNullException">raw is null.</exception>
        /// <exception cref="ArgumentException">Empty, a negative or non-finite value, or a zero sum.</exception>
        public static PreferenceWeights Normalize(IReadOnlyList<double> raw)
        {
            if (raw == null)
            {
                throw new ArgumentNullException(nameof(raw));
            }

            if (raw.Count == 0)
            {
                throw new ArgumentException("Preference weights require at least one component.", nameof(raw));
            }

            var sum = 0.0;
            for (var i = 0; i < raw.Count; i++)
            {
                var value = raw[i];
                if (double.IsNaN(value) || double.IsInfinity(value) || value < 0)
                {
                    throw new ArgumentException("Preference weight " + i + " must be finite and non-negative, got "
                        + value.ToString("R", CultureInfo.InvariantCulture) + ".", nameof(raw));
                }

                sum += value;
            }

            if (sum == 0.0)
            {
                throw new ArgumentException("Preference weights must not all be zero.", nameof(raw));
            }

            var components = new double[raw.Count];
            for (var i = 0; i < components.Length; i++)
            {
                components[i] = raw[i] / sum;
            }

            return new PreferenceWeights(components);
        }

        /// <summary>Equal weight on every objective.</summary>
        /// <param name="count">Number of objectives.</param>
        /// <returns>The weights.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Count is less than 1.</exception>
        public static PreferenceWeights Uniform(int count)
        {
            if (count < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Count must be at least 1, got " + count + ".");
            }

            return new PreferenceWeights(Enumerable.Repeat(1.0 / count, count).ToArray());
        }

        /// <summary>Copy of the components.</summary>
        /// <returns>A new array.</returns>
        public double[] ToArray()
        {
            return _components == null ? Array.Empty<double>() : (double[])_components.Clone();
        }

        /// <inheritdoc/>
        public bool Equals(PreferenceWeights other)
        {
            if (Count != other.Count)
            {
                return false;
            }

            for (var i = 0; i < Count; i++)
            {
                if (!_components[i].Equals(other._components[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return obj is PreferenceWeights other && Equals(other);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                var hash = 17;
                for (var i = 0; i < Count; i++)
                {
                    hash = (hash * 31) + _components[i].GetHashCode();
                }

                return hash;
            }
        }

        /// <summary>Formats as "[w0, w1, ...]" with invariant culture.</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return "[" + string.Join(", ", (_components ?? Array.Empty<double>()).Select(w => w.ToString("R", CultureInfo.InvariantCulture))) + "]";
        }

        internal static void RequireSameLength(CostVector cost, PreferenceWeights weights)
        {
            if (cost.Count != weights.Count)
            {
                throw new ArgumentException("Cost and weights have different lengths: " + cost.Count + " and " + weights.Count + ".");
            }
        }
    }
}
