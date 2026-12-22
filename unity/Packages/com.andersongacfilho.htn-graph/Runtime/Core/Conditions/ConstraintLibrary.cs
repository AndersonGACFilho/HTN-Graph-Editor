namespace HtnGraph.Conditions
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;

    /// <summary>Immutable set of constraints addressable by name.</summary>
    public sealed class ConstraintLibrary
    {
        private readonly Dictionary<string, Constraint> _byName;

        /// <summary>Creates a library; names must be unique.</summary>
        /// <param name="constraints">The constraints, in the order to keep.</param>
        /// <exception cref="ArgumentException">Two constraints share a name.</exception>
        /// <exception cref="ArgumentNullException">constraints or an element is null.</exception>
        public ConstraintLibrary(IEnumerable<Constraint> constraints)
        {
            if (constraints == null)
            {
                throw new ArgumentNullException(nameof(constraints));
            }

            _byName = new Dictionary<string, Constraint>(StringComparer.Ordinal);
            var ordered = new List<Constraint>();
            foreach (var constraint in constraints)
            {
                if (constraint == null)
                {
                    throw new ArgumentNullException(nameof(constraints), "A constraint is null");
                }

                if (_byName.ContainsKey(constraint.Name))
                {
                    throw new ArgumentException("Duplicate constraint name '" + constraint.Name + "'", nameof(constraints));
                }

                _byName.Add(constraint.Name, constraint);
                ordered.Add(constraint);
            }

            Constraints = new ReadOnlyCollection<Constraint>(ordered);
        }

        /// <summary>A library with no constraint.</summary>
        public static ConstraintLibrary Empty { get; } = new ConstraintLibrary(Array.Empty<Constraint>());

        /// <summary>Constraints in the order given.</summary>
        public IReadOnlyList<Constraint> Constraints { get; }

        /// <summary>Number of constraints.</summary>
        public int Count => Constraints.Count;

        /// <summary>Whether a constraint has this name (ordinal).</summary>
        /// <param name="name">The name.</param>
        /// <returns>Whether the library has it.</returns>
        /// <exception cref="ArgumentNullException">name is null.</exception>
        public bool Contains(string name)
        {
            return _byName.ContainsKey(name ?? throw new ArgumentNullException(nameof(name)));
        }

        /// <summary>Finds a constraint by name.</summary>
        /// <param name="name">The name.</param>
        /// <param name="constraint">The constraint, or null when absent.</param>
        /// <returns>Whether the library has it.</returns>
        /// <exception cref="ArgumentNullException">name is null.</exception>
        public bool TryGet(string name, out Constraint constraint)
        {
            return _byName.TryGetValue(name ?? throw new ArgumentNullException(nameof(name)), out constraint);
        }

        /// <summary>Gets a constraint by name.</summary>
        /// <param name="name">The name.</param>
        /// <returns>The constraint.</returns>
        /// <exception cref="ArgumentNullException">name is null.</exception>
        /// <exception cref="KeyNotFoundException">No constraint has this name.</exception>
        public Constraint Get(string name)
        {
            if (!TryGet(name, out var constraint))
            {
                throw new KeyNotFoundException("No constraint named '" + name + "'");
            }

            return constraint;
        }
    }
}
