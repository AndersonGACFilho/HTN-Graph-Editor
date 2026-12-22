namespace HtnGraph.Conditions
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Runtime.CompilerServices;
    using HtnGraph.World;

    /// <summary>Immutable named group of conditions that all must hold, or a named piece of free logic (forms 5 and 6).</summary>
    public sealed class Constraint : IEquatable<Constraint>
    {
        private readonly Condition[] _conditions;
        private readonly Func<IReadOnlyWorldState, bool> _check;
        private readonly ConstraintBase _logic;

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

        private Constraint(string name, Func<IReadOnlyWorldState, bool> check, ConstraintBase logic, FreeLogicOrigin origin)
        {
            Name = name.Trim();
            _conditions = Array.Empty<Condition>();
            Conditions = new ReadOnlyCollection<Condition>(_conditions);
            _check = check;
            _logic = logic;
            Origin = origin;
        }

        /// <summary>Name, trimmed; identifies the constraint in libraries, wires and logs.</summary>
        public string Name { get; }

        /// <summary>Conditions in declaration order; empty for free logic.</summary>
        public IReadOnlyList<Condition> Conditions { get; }

        /// <summary>Whether the constraint is free logic, so its conditions are not visible as data.</summary>
        public bool IsOpaque => Origin != null;

        /// <summary>Where the free logic lives; null for a data constraint.</summary>
        public FreeLogicOrigin Origin { get; }

        /// <summary>Creates a free-logic constraint from a lambda (form 5), capturing where it was written.</summary>
        /// <param name="name">Free-text name; trimmed.</param>
        /// <param name="check">Reads the state it receives and tells whether the constraint holds; must not write.</param>
        /// <param name="sourceFile">Filled by the compiler with the caller's file.</param>
        /// <param name="sourceLine">Filled by the compiler with the caller's line.</param>
        /// <returns>The constraint.</returns>
        /// <exception cref="ArgumentException">name is null, empty or whitespace.</exception>
        /// <exception cref="ArgumentNullException">check is null.</exception>
        public static Constraint Custom(
            string name, Func<IReadOnlyWorldState, bool> check, [CallerFilePath] string sourceFile = "", [CallerLineNumber] int sourceLine = 0)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Constraint name must not be empty", nameof(name));
            }

            return new Constraint(name, check ?? throw new ArgumentNullException(nameof(check)), null, FreeLogicOrigin.ForLambda(sourceFile, sourceLine));
        }

        /// <summary>Wraps a ConstraintBase instance (form 6); the constraint's name is logic.Name, read once.</summary>
        /// <param name="logic">The instance.</param>
        /// <returns>The constraint.</returns>
        /// <exception cref="ArgumentNullException">logic is null.</exception>
        /// <exception cref="ArgumentException">logic.Name is null, empty or whitespace.</exception>
        public static Constraint FromClass(ConstraintBase logic)
        {
            if (logic == null)
            {
                throw new ArgumentNullException(nameof(logic));
            }

            var name = logic.Name;
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Constraint class '" + logic.GetType().FullName + "' has an empty Name", nameof(logic));
            }

            return new Constraint(name, null, logic, FreeLogicOrigin.ForClass(logic.GetType()));
        }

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

            if (Origin != null)
            {
                return EvaluateFreeLogic(state);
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

        /// <summary>
        /// Same name (ordinal) and equal conditions in the same order; for free logic, same name, origin and the same
        /// delegate (lambda) or equal instances (class). Free logic never equals data.
        /// </summary>
        /// <param name="other">The constraint to compare with.</param>
        /// <returns>Whether both constraints are the same.</returns>
        public bool Equals(Constraint other)
        {
            if (other == null
                || !string.Equals(Name, other.Name, StringComparison.Ordinal)
                || IsOpaque != other.IsOpaque
                || _conditions.Length != other._conditions.Length)
            {
                return false;
            }

            if (IsOpaque)
            {
                return Origin.Equals(other.Origin) && (_check != null ? _check.Equals(other._check) : _logic.Equals(other._logic));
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
                if (IsOpaque)
                {
                    hash = (hash * 397) ^ (int)Origin.Kind;
                    return Origin.LogicType != null ? (hash * 397) ^ Origin.LogicType.GetHashCode() : hash;
                }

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

        /// <summary>Copy under another name with the same conditions or the same free logic and origin (used by Include).</summary>
        /// <param name="name">The new name.</param>
        /// <returns>The copy.</returns>
        internal Constraint WithName(string name)
        {
            return IsOpaque ? new Constraint(name, _check, _logic, Origin) : new Constraint(name, _conditions);
        }

        internal void AddUnsatisfied(IReadOnlyWorldState state, List<UnsatisfiedCondition> unsatisfied)
        {
            if (IsOpaque)
            {
                if (!EvaluateFreeLogic(state))
                {
                    unsatisfied.Add(new UnsatisfiedCondition(this, null, null));
                }

                return;
            }

            foreach (var condition in _conditions)
            {
                if (!condition.IsSatisfied(state))
                {
                    var present = state.TryGetValue(condition.Key, out var actual);
                    unsatisfied.Add(new UnsatisfiedCondition(this, condition, present ? actual : (WorldValue?)null));
                }
            }
        }

        private bool EvaluateFreeLogic(IReadOnlyWorldState state)
        {
            var before = state.Version;
            var result = _check != null ? _check(state) : _logic.IsSatisfied(state);
            if (state.Version != before)
            {
                throw new InvalidOperationException("Free-logic constraint '" + Name + "' (" + Origin + ") changed the world state; constraints must only read it.");
            }

            return result;
        }
    }
}
