namespace HtnGraph.Cost
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>Immutable vector of costs, one component per objective; lower is better.</summary>
    public readonly struct CostVector : IEquatable<CostVector>
    {
        private readonly double[] _components;

        /// <summary>Creates a vector that copies the given components.</summary>
        /// <param name="components">The components.</param>
        /// <exception cref="ArgumentNullException">components is null.</exception>
        /// <exception cref="ArgumentException">A component is NaN or infinite.</exception>
        public CostVector(IReadOnlyList<double> components)
        {
            if (components == null)
            {
                throw new ArgumentNullException(nameof(components));
            }

            _components = new double[components.Count];
            for (var i = 0; i < _components.Length; i++)
            {
                var value = components[i];
                if (double.IsNaN(value) || double.IsInfinity(value))
                {
                    throw new ArgumentException(
                        "Cost component " + i + " is not finite: " + value.ToString("R", CultureInfo.InvariantCulture) + ".", nameof(components));
                }

                _components[i] = value;
            }
        }

        private CostVector(double[] owned, bool _)
        {
            _components = owned;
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

        /// <summary>The zero vector of the given length.</summary>
        /// <param name="count">The length.</param>
        /// <returns>The vector.</returns>
        /// <exception cref="ArgumentOutOfRangeException">count is negative.</exception>
        public static CostVector Zero(int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            return new CostVector(new double[count], true);
        }

        /// <summary>Takes ownership of an array the caller no longer uses; checks every component.</summary>
        internal static CostVector FromOwned(double[] components)
        {
            for (var i = 0; i < components.Length; i++)
            {
                if (double.IsNaN(components[i]) || double.IsInfinity(components[i]))
                {
                    throw new ArgumentException(
                        "Cost component " + i + " is not finite: " + components[i].ToString("R", CultureInfo.InvariantCulture) + ".", nameof(components));
                }
            }

            return new CostVector(components, true);
        }

        /// <summary>Component-wise sum.</summary>
        /// <param name="other">The other vector.</param>
        /// <returns>The sum.</returns>
        /// <exception cref="ArgumentException">Lengths differ.</exception>
        public CostVector Add(CostVector other)
        {
            RequireSameLength(other);
            if (Count == 0)
            {
                return default;
            }

            var sum = new double[Count];
            for (var i = 0; i < sum.Length; i++)
            {
                sum[i] = _components[i] + other._components[i];
            }

            return new CostVector(sum, true);
        }

        /// <summary>Component-wise difference.</summary>
        /// <param name="other">The other vector.</param>
        /// <returns>The difference.</returns>
        /// <exception cref="ArgumentException">Lengths differ.</exception>
        public CostVector Subtract(CostVector other)
        {
            RequireSameLength(other);
            if (Count == 0)
            {
                return default;
            }

            var difference = new double[Count];
            for (var i = 0; i < difference.Length; i++)
            {
                difference[i] = _components[i] - other._components[i];
            }

            return new CostVector(difference, true);
        }

        /// <summary>The same vector read as a return, higher is better (every component negated).</summary>
        /// <returns>The negated vector.</returns>
        public CostVector ToReturn()
        {
            if (Count == 0)
            {
                return default;
            }

            var negated = new double[Count];
            for (var i = 0; i < negated.Length; i++)
            {
                negated[i] = _components[i] == 0.0 ? 0.0 : -_components[i];
            }

            return new CostVector(negated, true);
        }

        /// <summary>Whether this vector is no worse in every component and strictly better in one.</summary>
        /// <param name="other">The other vector.</param>
        /// <returns>Whether this vector dominates the other.</returns>
        /// <exception cref="ArgumentException">Lengths differ.</exception>
        public bool Dominates(CostVector other)
        {
            RequireSameLength(other);
            var strictlyBetter = false;
            for (var i = 0; i < Count; i++)
            {
                if (_components[i] > other._components[i])
                {
                    return false;
                }

                if (_components[i] < other._components[i])
                {
                    strictlyBetter = true;
                }
            }

            return strictlyBetter;
        }

        /// <summary>Copy of the components.</summary>
        /// <returns>A new array.</returns>
        public double[] ToArray()
        {
            return _components == null ? Array.Empty<double>() : (double[])_components.Clone();
        }

        /// <inheritdoc/>
        public bool Equals(CostVector other)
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
            return obj is CostVector other && Equals(other);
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

        /// <summary>Formats as "(c0, c1, ...)" with invariant culture and "R" round-trip format.</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return "(" + string.Join(", ", (_components ?? Array.Empty<double>()).Select(c => c.ToString("R", CultureInfo.InvariantCulture))) + ")";
        }

        private void RequireSameLength(CostVector other)
        {
            if (Count != other.Count)
            {
                throw new ArgumentException("Cost vectors have different lengths: " + Count + " and " + other.Count + ".", nameof(other));
            }
        }
    }
}
