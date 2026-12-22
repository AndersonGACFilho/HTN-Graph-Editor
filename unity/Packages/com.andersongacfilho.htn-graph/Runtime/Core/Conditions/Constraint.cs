namespace HtnGraph.Conditions
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using HtnGraph.World;

    /// <summary>Immutable named group of conditions that all must hold.</summary>
    public sealed class Constraint : IEquatable<Constraint>
    {
        private readonly Condition[] _conditions;

        /// <summary>Creates a constraint from conditions in evaluation order.</summary>
        /// <param name="name">Free-text name; trimmed.</param>
        /// <param name="conditions">Conditions in evaluation order.</param>
        /// <exception cref="ArgumentException">name is null, empty or whitespace.</exception>
        /// <exception cref="ArgumentNullException">conditions or one of its elements is null.</exception>
        public Constraint(string name, params Condition[] conditions)
            : this(name, (IEnumerable<Condition>)conditions)
        {
        }

        /// <summary>Creates a constraint from conditions in evaluation order.</summary>
        /// <param name="name">Free-text name; trimmed.</param>
        /// <param name="conditions">Conditions in evaluation order.</param>
        /// <exception cref="ArgumentException">name is null, empty or whitespace.</exception>
        /// <exception cref="ArgumentNullException">conditions or one of its elements is null.</exception>
        public Constraint(string name, IEnumerable<Condition> conditions)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Constraint name must not be empty", nameof(name));
            }

            if (conditions == null)
            {
                throw new ArgumentNullException(nameof(conditions));
            }

            var list = new List<Condition>();
            foreach (var condition in conditions)
            {
                list.Add(condition ?? throw new ArgumentNullException(nameof(conditions), "A condition is null"));
            }

            Name = name.Trim();
            _conditions = list.ToArray();
            Conditions = new ReadOnlyCollection<Condition>(_conditions);
        }

        /// <summary>Name, trimmed; identifies the constraint in libraries, wires and logs.</summary>
        public string Name { get; }

        /// <summary>Conditions in declaration order.</summary>
        public IReadOnlyList<Condition> Conditions { get; }

        /// <summary>Creates a constraint whose conditions are declared through a builder.</summary>
        /// <param name="name">Free-text name; trimmed.</param>
        /// <param name="define">Called once with a new builder.</param>
        /// <returns>The constraint.</returns>
        /// <exception cref="ArgumentNullException">define is null.</exception>
        public static Constraint Named(string name, Action<ConditionListBuilder> define)
        {
            if (define == null)
            {
                throw new ArgumentNullException(nameof(define));
            }

            var builder = new ConditionListBuilder();
            define(builder);
            return new Constraint(name, builder.ToList());
        }

        /// <summary>Whether every condition holds; stops at the first one that does not.</summary>
        /// <param name="state">The state to test.</param>
        /// <returns>Whether the constraint holds.</returns>
        /// <exception cref="ArgumentNullException">state is null.</exception>
        public bool IsSatisfied(IReadOnlyWorldState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            for (var i = 0; i < _conditions.Length; i++)
            {
                if (!_conditions[i].IsSatisfied(state))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Every condition that does not hold, in declaration order.</summary>
        /// <param name="state">The state to test.</param>
        /// <returns>The failing conditions; empty when every condition holds.</returns>
        /// <exception cref="ArgumentNullException">state is null.</exception>
        public IReadOnlyList<UnsatisfiedCondition> FindUnsatisfied(IReadOnlyWorldState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            var unsatisfied = new List<UnsatisfiedCondition>();
            AddUnsatisfied(state, unsatisfied);
            return unsatisfied;
        }

        /// <summary>Same name (ordinal) and equal conditions in the same order.</summary>
        /// <param name="other">The constraint to compare with.</param>
        /// <returns>Whether both constraints are the same.</returns>
        public bool Equals(Constraint other)
        {
            if (other == null
                || !string.Equals(Name, other.Name, StringComparison.Ordinal)
                || _conditions.Length != other._conditions.Length)
            {
                return false;
            }

            for (var i = 0; i < _conditions.Length; i++)
            {
                if (!_conditions[i].Equals(other._conditions[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return Equals(obj as Constraint);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                var hash = StringComparer.Ordinal.GetHashCode(Name);
                foreach (var condition in _conditions)
                {
                    hash = (hash * 397) ^ condition.GetHashCode();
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

        internal void AddUnsatisfied(IReadOnlyWorldState state, List<UnsatisfiedCondition> unsatisfied)
        {
            foreach (var condition in _conditions)
            {
                if (!condition.IsSatisfied(state))
                {
                    var present = state.TryGetValue(condition.Key, out var actual);
                    unsatisfied.Add(new UnsatisfiedCondition(this, condition, present ? actual : (WorldValue?)null));
                }
            }
        }
    }
}
