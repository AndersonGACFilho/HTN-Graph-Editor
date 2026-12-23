namespace HtnGraph.Native
{
    using System;
    using HtnGraph.Conditions;

    /// <summary>Declares the conditions and ordered subtasks of one method (the mirror of <c>MethodBuilder</c>).</summary>
    public sealed class NativeMethodBuilder
    {
        private readonly NativeDomainBuilder _owner;
        private readonly NativeCompoundBuilder _parent;
        private readonly int _method;

        internal NativeMethodBuilder(NativeDomainBuilder owner, NativeCompoundBuilder parent, int method)
        {
            _owner = owner;
            _parent = parent;
            _method = method;
        }

        private NativeDomain Domain => _owner.Domain;

        /// <summary>Adds a C# core data constraint as a precondition.</summary>
        /// <param name="constraint">The constraint.</param>
        /// <returns>This builder.</returns>
        public NativeMethodBuilder Condition(Constraint constraint)
        {
            Domain.MethodCondition(_method, Domain.ConstraintObject(constraint), false);
            return this;
        }

        /// <summary>Adds a free-logic class as a precondition.</summary>
        /// <param name="logic">The constraint class instance.</param>
        /// <returns>This builder.</returns>
        public NativeMethodBuilder Condition(NativeConstraintBase logic)
        {
            Domain.MethodCondition(_method, Domain.NewConstraintClass(logic), false);
            return this;
        }

        /// <summary>Adds a precondition by constraint name, resolved when building.</summary>
        /// <param name="constraintName">The constraint name.</param>
        /// <returns>This builder.</returns>
        public NativeMethodBuilder Condition(string constraintName)
        {
            Domain.EnsureNotBuilt();
            Domain.MethodConditionNamed(_method, constraintName, false);
            return this;
        }

        /// <summary>Defines a named constraint inline, registers it and adds it as a precondition.</summary>
        /// <param name="name">The constraint name.</param>
        /// <param name="define">Declares its conditions.</param>
        /// <returns>This builder.</returns>
        public NativeMethodBuilder Condition(string name, Action<NativeConditionListBuilder> define)
        {
            Domain.MethodCondition(_method, Inline(name, define), false);
            return this;
        }

        /// <summary>Adds a C# core data constraint as an invariant.</summary>
        /// <param name="constraint">The constraint.</param>
        /// <returns>This builder.</returns>
        public NativeMethodBuilder Invariant(Constraint constraint)
        {
            Domain.MethodCondition(_method, Domain.ConstraintObject(constraint), true);
            return this;
        }

        /// <summary>Adds a free-logic class as an invariant.</summary>
        /// <param name="logic">The constraint class instance.</param>
        /// <returns>This builder.</returns>
        public NativeMethodBuilder Invariant(NativeConstraintBase logic)
        {
            Domain.MethodCondition(_method, Domain.NewConstraintClass(logic), true);
            return this;
        }

        /// <summary>Adds an invariant by constraint name, resolved when building.</summary>
        /// <param name="constraintName">The constraint name.</param>
        /// <returns>This builder.</returns>
        public NativeMethodBuilder Invariant(string constraintName)
        {
            Domain.EnsureNotBuilt();
            Domain.MethodConditionNamed(_method, constraintName, true);
            return this;
        }

        /// <summary>Defines a named constraint inline, registers it and adds it as an invariant.</summary>
        /// <param name="name">The constraint name.</param>
        /// <param name="define">Declares its conditions.</param>
        /// <returns>This builder.</returns>
        public NativeMethodBuilder Invariant(string name, Action<NativeConditionListBuilder> define)
        {
            Domain.MethodCondition(_method, Inline(name, define), true);
            return this;
        }

        /// <summary>Declares a new primitive task as the next subtask; id defaults to the ID derived from the name.</summary>
        /// <param name="name">Display name of the primitive.</param>
        /// <param name="id">Stable task ID, or null to derive it from the name.</param>
        /// <returns>The builder of the primitive.</returns>
        public NativePrimitiveBuilder Action(string name, string id = null)
        {
            Domain.EnsureNotBuilt();
            return new NativePrimitiveBuilder(_owner, this, Domain.DeclareAction(_method, name, id));
        }

        /// <summary>Adds a primitive declared elsewhere in this builder or an included domain, by name or ID.</summary>
        /// <param name="nameOrId">The primitive's name or ID.</param>
        /// <returns>This builder.</returns>
        public NativeMethodBuilder UsePrimitive(string nameOrId)
        {
            Domain.EnsureNotBuilt();
            Domain.UsePrimitive(_method, nameOrId);
            return this;
        }

        /// <summary>Adds a call to a compound of this builder or an included domain, by name or ID.</summary>
        /// <param name="compoundNameOrId">The compound's name or ID.</param>
        /// <returns>This builder.</returns>
        public NativeMethodBuilder Call(string compoundNameOrId)
        {
            Domain.EnsureNotBuilt();
            Domain.Call(_method, compoundNameOrId);
            return this;
        }

        /// <summary>Returns to the compound builder.</summary>
        /// <returns>The compound builder.</returns>
        public NativeCompoundBuilder End()
        {
            Domain.EnsureNotBuilt();
            return _parent;
        }

        private int Inline(string name, Action<NativeConditionListBuilder> define)
        {
            Domain.EnsureNotBuilt();
            var created = Domain.NewConstraint(name, define);
            Domain.RegisterConstraint(created);
            return created;
        }
    }
}
