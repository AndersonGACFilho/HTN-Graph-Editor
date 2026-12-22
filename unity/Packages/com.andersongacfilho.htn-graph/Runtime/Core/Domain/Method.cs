namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using HtnGraph.Conditions;
    using HtnGraph.World;

    /// <summary>One way to decompose a compound task: conditions and ordered subtasks.</summary>
    public sealed class Method
    {
        /// <summary>Creates a method.</summary>
        /// <param name="id">Stable method ID "compound.method", optionally qualified; trimmed.</param>
        /// <param name="name">Display name; trimmed.</param>
        /// <param name="preconditions">Conditions that justify starting the method.</param>
        /// <param name="subtasks">Subtasks in port order; each a PrimitiveTask or a CompoundTask.</param>
        /// <param name="invariants">Conditions that justify continuing the method, or null for none.</param>
        /// <exception cref="DomainDefinitionException">Invalid ID or blank name.</exception>
        /// <exception cref="ArgumentNullException">A null collection or element.</exception>
        /// <exception cref="UnknownTaskTypeException">A subtask is neither a PrimitiveTask nor a CompoundTask.</exception>
        public Method(
            string id,
            string name,
            IEnumerable<Constraint> preconditions,
            IEnumerable<ITask> subtasks,
            IEnumerable<Constraint> invariants = null)
        {
            Id = StableId.RequireMethodId(id);
            Name = StableId.RequireName(name, "method", Id);
            Preconditions = Elements.ReadOnly(
                preconditions ?? throw new ArgumentNullException(nameof(preconditions)), nameof(preconditions));
            var tasks = Elements.ToArray(subtasks ?? throw new ArgumentNullException(nameof(subtasks)), nameof(subtasks));
            foreach (var task in tasks)
            {
                if (!(task is PrimitiveTask) && !(task is CompoundTask))
                {
                    throw new UnknownTaskTypeException(task);
                }
            }

            Subtasks = new ReadOnlyCollection<ITask>(tasks);
            Invariants = Elements.ReadOnly(invariants, nameof(invariants));
        }

        /// <summary>Stable ID "compound.method", optionally qualified.</summary>
        public string Id { get; }

        /// <summary>Display name.</summary>
        public string Name { get; }

        /// <summary>Conditions that justify starting the method.</summary>
        public IReadOnlyList<Constraint> Preconditions { get; }

        /// <summary>Conditions that justify continuing the method; empty by default.</summary>
        public IReadOnlyList<Constraint> Invariants { get; }

        /// <summary>Subtasks in port order (port 1 first).</summary>
        public IReadOnlyList<ITask> Subtasks { get; }

        /// <summary>Whether preconditions and invariants all hold (the planner's feasibility test).</summary>
        /// <param name="state">The state to test.</param>
        /// <returns>Whether the method may be chosen.</returns>
        public bool IsFeasible(IReadOnlyWorldState state)
        {
            return ConstraintEvaluation.AreSatisfied(Preconditions, state)
                && ConstraintEvaluation.AreSatisfied(Invariants, state);
        }

        /// <summary>Whether the invariants hold (the test for a method already opened).</summary>
        /// <param name="state">The state to test.</param>
        /// <returns>Whether continuing still makes sense.</returns>
        public bool AreInvariantsSatisfied(IReadOnlyWorldState state)
        {
            return ConstraintEvaluation.AreSatisfied(Invariants, state);
        }

        /// <summary>"Method(id)".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return "Method(" + Id + ")";
        }
    }
}
