namespace HtnGraph.Cost
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.World;

    /// <summary>Ordered, non-empty set of objectives with unique names; defines the cost-vector layout.</summary>
    public sealed class ObjectiveSet : IReadOnlyList<IObjective>
    {
        private readonly IObjective[] _objectives;

        /// <summary>Creates the set, keeping the given order.</summary>
        /// <param name="objectives">The objectives.</param>
        /// <exception cref="ArgumentNullException">objectives or an element is null.</exception>
        /// <exception cref="ArgumentException">The sequence is empty or two objectives share a name.</exception>
        public ObjectiveSet(IEnumerable<IObjective> objectives)
        {
            if (objectives == null)
            {
                throw new ArgumentNullException(nameof(objectives));
            }

            _objectives = objectives.ToArray();
            if (_objectives.Any(objective => objective == null))
            {
                throw new ArgumentNullException(nameof(objectives), "An objective is null");
            }

            if (_objectives.Length == 0)
            {
                throw new ArgumentException("An objective set requires at least one objective.", nameof(objectives));
            }

            var repeated = _objectives.GroupBy(objective => objective.Name, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();
            if (repeated.Count > 0)
            {
                throw new ArgumentException("Objective names must be unique; repeated: " + string.Join(", ", repeated) + ".", nameof(objectives));
            }

            Names = _objectives.Select(objective => objective.Name).ToArray();
            Keys = _objectives.SelectMany(objective => objective.Keys).Distinct(StringComparer.Ordinal).ToArray();
        }

        /// <inheritdoc/>
        public int Count => _objectives.Length;

        /// <summary>Name of each component, in vector order.</summary>
        public IReadOnlyList<string> Names { get; }

        /// <summary>Distinct keys read by any objective, in first-seen order.</summary>
        public IReadOnlyList<string> Keys { get; }

        /// <inheritdoc/>
        public IObjective this[int index] => _objectives[index];

        /// <summary>Index of the objective with this name, or -1.</summary>
        /// <param name="name">The name.</param>
        /// <returns>The index, or -1.</returns>
        public int IndexOf(string name)
        {
            for (var i = 0; i < _objectives.Length; i++)
            {
                if (string.Equals(_objectives[i].Name, name, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Measures every objective over one transition.</summary>
        /// <param name="before">State before the transition.</param>
        /// <param name="after">State after the transition.</param>
        /// <returns>One component per objective, in order.</returns>
        public CostVector Measure(IReadOnlyWorldState before, IReadOnlyWorldState after)
        {
            var components = new double[_objectives.Length];
            for (var i = 0; i < components.Length; i++)
            {
                components[i] = _objectives[i].Measure(before, after);
            }

            return CostVector.FromOwned(components);
        }

        /// <inheritdoc/>
        public IEnumerator<IObjective> GetEnumerator()
        {
            return ((IEnumerable<IObjective>)_objectives).GetEnumerator();
        }

        /// <inheritdoc/>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
