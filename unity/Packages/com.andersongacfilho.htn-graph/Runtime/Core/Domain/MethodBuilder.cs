namespace HtnGraph.Domain
{
    using System;
    using HtnGraph.Conditions;

    /// <summary>Declares the conditions and ordered subtasks of one method.</summary>
    public sealed class MethodBuilder
    {
        private readonly DomainBuilder _owner;
        private readonly CompoundBuilder _parent;
        private readonly DomainAssembler.MethodDeclaration _declaration;

        internal MethodBuilder(DomainBuilder owner, CompoundBuilder parent, DomainAssembler.MethodDeclaration declaration)
        {
            _owner = owner;
            _parent = parent;
            _declaration = declaration;
        }

        /// <summary>Adds a precondition constraint object (form 1 or 2).</summary>
        /// <param name="constraint">The constraint.</param>
        /// <returns>This builder.</returns>
        public MethodBuilder Condition(Constraint constraint)
        {
            _declaration.Preconditions.Add(ByObject(constraint));
            return this;
        }

        /// <summary>Adds a free-logic class as a precondition (form 6).</summary>
        /// <param name="logic">The constraint class instance.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException">logic is null.</exception>
        public MethodBuilder Condition(ConstraintBase logic)
        {
            return Condition(Constraint.FromClass(logic));
        }

        /// <summary>Adds a free-logic class as an invariant (form 6).</summary>
        /// <param name="logic">The constraint class instance.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException">logic is null.</exception>
        public MethodBuilder Invariant(ConstraintBase logic)
        {
            return Invariant(Constraint.FromClass(logic));
        }

        /// <summary>Adds a precondition by constraint name, resolved at Build (form 4).</summary>
        /// <param name="constraintName">The constraint name.</param>
        /// <returns>This builder.</returns>
        public MethodBuilder Condition(string constraintName)
        {
            _declaration.Preconditions.Add(ByName(constraintName));
            return this;
        }

        /// <summary>Defines a named constraint inline and adds it as a precondition (form 3).</summary>
        /// <param name="name">The constraint name.</param>
        /// <param name="define">Declares its conditions.</param>
        /// <returns>This builder.</returns>
        public MethodBuilder Condition(string name, Action<ConditionListBuilder> define)
        {
            _declaration.Preconditions.Add(Inline(name, define));
            return this;
        }

        /// <summary>Adds an invariant constraint object.</summary>
        /// <param name="constraint">The constraint.</param>
        /// <returns>This builder.</returns>
        public MethodBuilder Invariant(Constraint constraint)
        {
            _declaration.Invariants.Add(ByObject(constraint));
            return this;
        }

        /// <summary>Adds an invariant by constraint name, resolved at Build.</summary>
        /// <param name="constraintName">The constraint name.</param>
        /// <returns>This builder.</returns>
        public MethodBuilder Invariant(string constraintName)
        {
            _declaration.Invariants.Add(ByName(constraintName));
            return this;
        }

        /// <summary>Defines a named constraint inline and adds it as an invariant.</summary>
        /// <param name="name">The constraint name.</param>
        /// <param name="define">Declares its conditions.</param>
        /// <returns>This builder.</returns>
        public MethodBuilder Invariant(string name, Action<ConditionListBuilder> define)
        {
            _declaration.Invariants.Add(Inline(name, define));
            return this;
        }

        /// <summary>
        /// Declares a new primitive task as the next subtask; id defaults to StableId.FromName(name).
        /// </summary>
        /// <param name="name">Display name of the primitive.</param>
        /// <param name="id">Stable task ID, or null to derive it from the name.</param>
        /// <returns>The builder of the primitive.</returns>
        public PrimitiveBuilder Action(string name, string id = null)
        {
            _owner.EnsureNotBuilt();
            var primitive = new DomainAssembler.PrimitiveDeclaration(DomainBuilder.RequireName(name, nameof(name)), id?.Trim());
            _owner.Primitives.Add(primitive);
            _declaration.Subtasks.Add(new DomainAssembler.SubtaskReference(
                DomainAssembler.SubtaskKind.Declared, primitive, null, null));
            return new PrimitiveBuilder(_owner, this, primitive);
        }

        /// <summary>
        /// Adds a primitive declared elsewhere in this builder or an included domain, by name or ID.
        /// </summary>
        /// <param name="nameOrId">The primitive's name or ID.</param>
        /// <returns>This builder.</returns>
        public MethodBuilder UsePrimitive(string nameOrId)
        {
            _owner.EnsureNotBuilt();
            _declaration.Subtasks.Add(new DomainAssembler.SubtaskReference(
                DomainAssembler.SubtaskKind.UsePrimitive, null, DomainBuilder.RequireName(nameOrId, nameof(nameOrId)), null));
            return this;
        }

        /// <summary>Adds a call to a compound of this builder or an included domain, by name or ID.</summary>
        /// <param name="compoundNameOrId">The compound's name or ID.</param>
        /// <returns>This builder.</returns>
        public MethodBuilder Call(string compoundNameOrId)
        {
            _owner.EnsureNotBuilt();
            _declaration.Subtasks.Add(new DomainAssembler.SubtaskReference(
                DomainAssembler.SubtaskKind.Call, null, DomainBuilder.RequireName(compoundNameOrId, nameof(compoundNameOrId)), null));
            return this;
        }

        /// <summary>Adds a prebuilt PrimitiveTask or CompoundTask object as the next subtask.</summary>
        /// <param name="task">The task.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="UnknownTaskTypeException">task is neither a PrimitiveTask nor a CompoundTask.</exception>
        public MethodBuilder Task(ITask task)
        {
            _owner.EnsureNotBuilt();
            if (task == null)
            {
                throw new ArgumentNullException(nameof(task));
            }

            if (!(task is PrimitiveTask) && !(task is CompoundTask))
            {
                throw new UnknownTaskTypeException(task);
            }

            _declaration.Subtasks.Add(new DomainAssembler.SubtaskReference(DomainAssembler.SubtaskKind.Task, null, null, task));
            return this;
        }

        /// <summary>Returns to the compound builder.</summary>
        /// <returns>The compound builder.</returns>
        public CompoundBuilder End()
        {
            _owner.EnsureNotBuilt();
            return _parent;
        }

        private DomainAssembler.Reference<Constraint> ByObject(Constraint constraint)
        {
            _owner.EnsureNotBuilt();
            return DomainAssembler.Reference<Constraint>.To(constraint ?? throw new ArgumentNullException(nameof(constraint)));
        }

        private DomainAssembler.Reference<Constraint> ByName(string constraintName)
        {
            _owner.EnsureNotBuilt();
            return DomainAssembler.Reference<Constraint>.Named(DomainBuilder.RequireName(constraintName, nameof(constraintName)));
        }

        private DomainAssembler.Reference<Constraint> Inline(string name, Action<ConditionListBuilder> define)
        {
            _owner.EnsureNotBuilt();
            var constraint = Constraint.Named(name, define);
            _owner.ConstraintRegistrations.Add(constraint);
            return DomainAssembler.Reference<Constraint>.To(constraint);
        }
    }
}
