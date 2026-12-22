namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using HtnGraph.World;

    /// <summary>Abstract task decomposed by one of its methods.</summary>
    public sealed class CompoundTask : ITask
    {
        private readonly List<Method> _methods = new List<Method>();

        /// <summary>Creates a compound task with no methods yet.</summary>
        /// <param name="id">Stable task ID; trimmed.</param>
        /// <param name="name">Display name; trimmed.</param>
        /// <param name="isBehavior">Behavior tag; orders tool lists only.</param>
        /// <exception cref="DomainDefinitionException">Invalid ID or blank name.</exception>
        public CompoundTask(string id, string name, bool isBehavior = false)
        {
            Id = StableId.RequireTaskId(id);
            Name = StableId.RequireName(name, "compound", Id);
            IsBehavior = isBehavior;
            Methods = new ReadOnlyCollection<Method>(_methods);
        }

        /// <inheritdoc/>
        public string Id { get; }

        /// <inheritdoc/>
        public string Name { get; }

        /// <summary>Behavior tag: only orders the root task list in tools; ignored by the planner.</summary>
        public bool IsBehavior { get; }

        /// <summary>Methods in port order.</summary>
        public IReadOnlyList<Method> Methods { get; }

        /// <summary>Whether a Domain has frozen this task; frozen tasks reject new methods.</summary>
        public bool IsFrozen { get; private set; }

        /// <summary>Appends a method as the next port.</summary>
        /// <param name="method">The method.</param>
        /// <exception cref="ArgumentNullException">method is null.</exception>
        /// <exception cref="InvalidOperationException">The task is frozen.</exception>
        /// <exception cref="DomainDefinitionException">Another method of this task has the same ID.</exception>
        public void AddMethod(Method method)
        {
            if (method == null)
            {
                throw new ArgumentNullException(nameof(method));
            }

            if (IsFrozen)
            {
                throw new InvalidOperationException("Compound '" + Id + "' belongs to a built domain and cannot change");
            }

            foreach (var existing in _methods)
            {
                if (string.Equals(existing.Id, method.Id, StringComparison.Ordinal))
                {
                    throw StableId.Problem("Duplicate method ID '" + method.Id + "' in compound '" + Id + "'");
                }
            }

            _methods.Add(method);
        }

        /// <summary>Clears destination and appends the feasible methods in port order.</summary>
        /// <param name="state">The state to test.</param>
        /// <param name="destination">The list to fill.</param>
        /// <exception cref="ArgumentNullException">state or destination is null.</exception>
        public void CollectFeasibleMethods(IReadOnlyWorldState state, List<Method> destination)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            destination.Clear();
            for (var i = 0; i < _methods.Count; i++)
            {
                if (_methods[i].IsFeasible(state))
                {
                    destination.Add(_methods[i]);
                }
            }
        }

        /// <summary>"Compound(id)".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return "Compound(" + Id + ")";
        }

        internal void Freeze()
        {
            IsFrozen = true;
        }
    }
}
