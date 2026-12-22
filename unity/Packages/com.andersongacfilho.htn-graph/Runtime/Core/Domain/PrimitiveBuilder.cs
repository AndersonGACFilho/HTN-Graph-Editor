namespace HtnGraph.Domain
{
    using System;
    using System.Runtime.CompilerServices;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.Execution;

    /// <summary>Declares the action, preconditions and effects of one primitive task.</summary>
    public sealed class PrimitiveBuilder
    {
        private readonly DomainBuilder _owner;
        private readonly MethodBuilder _parent;
        private readonly DomainAssembler.PrimitiveDeclaration _declaration;

        internal PrimitiveBuilder(DomainBuilder owner, MethodBuilder parent, DomainAssembler.PrimitiveDeclaration declaration)
        {
            _owner = owner;
            _parent = parent;
            _declaration = declaration;
        }

        /// <summary>Binds the action by its stable action ID.</summary>
        /// <param name="actionId">The action ID.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="InvalidOperationException">An action is already bound.</exception>
        public PrimitiveBuilder Do(string actionId)
        {
            _owner.EnsureNotBuilt();
            var id = DomainBuilder.RequireName(actionId, nameof(actionId));
            if (_declaration.ActionId != null || _declaration.InlineTick != null)
            {
                throw new InvalidOperationException("Primitive '" + _declaration.Name + "' already has an action");
            }

            _declaration.ActionId = id;
            return this;
        }

        /// <summary>
        /// Binds a lambda action; at Build the primitive gets the generated ID "inline." followed by
        /// its own ID with "/" replaced by ".", and the lambda is added to <see cref="DomainBuilder.InlineActions"/>.
        /// </summary>
        /// <param name="tick">The lambda.</param>
        /// <param name="sourceFile">Filled by the compiler.</param>
        /// <param name="sourceLine">Filled by the compiler.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException">tick is null.</exception>
        /// <exception cref="InvalidOperationException">An action is already bound.</exception>
        public PrimitiveBuilder Do(
            Func<AgentContext, TaskStatus> tick, [CallerFilePath] string sourceFile = "", [CallerLineNumber] int sourceLine = 0)
        {
            _owner.EnsureNotBuilt();
            if (tick == null)
            {
                throw new ArgumentNullException(nameof(tick));
            }

            if (_declaration.ActionId != null || _declaration.InlineTick != null)
            {
                throw new InvalidOperationException("Primitive '" + _declaration.Name + "' already has an action");
            }

            _declaration.InlineTick = tick;
            _declaration.SourceFile = sourceFile;
            _declaration.SourceLine = sourceLine;
            return this;
        }

        /// <summary>Adds a precondition constraint object.</summary>
        /// <param name="constraint">The constraint.</param>
        /// <returns>This builder.</returns>
        public PrimitiveBuilder Condition(Constraint constraint)
        {
            _owner.EnsureNotBuilt();
            _declaration.Preconditions.Add(DomainAssembler.Reference<Constraint>.To(
                constraint ?? throw new ArgumentNullException(nameof(constraint))));
            return this;
        }

        /// <summary>Adds a free-logic class as a precondition (form 6).</summary>
        /// <param name="logic">The constraint class instance.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException">logic is null.</exception>
        public PrimitiveBuilder Condition(ConstraintBase logic)
        {
            return Condition(Constraint.FromClass(logic));
        }

        /// <summary>Adds a free-logic class as an effect set (form 6).</summary>
        /// <param name="logic">The effect class instance.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException">logic is null.</exception>
        public PrimitiveBuilder Effect(EffectBase logic)
        {
            return Effect(EffectSet.FromClass(logic));
        }

        /// <summary>Adds a precondition by constraint name, resolved at Build.</summary>
        /// <param name="constraintName">The constraint name.</param>
        /// <returns>This builder.</returns>
        public PrimitiveBuilder Condition(string constraintName)
        {
            _owner.EnsureNotBuilt();
            _declaration.Preconditions.Add(DomainAssembler.Reference<Constraint>.Named(
                DomainBuilder.RequireName(constraintName, nameof(constraintName))));
            return this;
        }

        /// <summary>Defines a named constraint inline and adds it as a precondition.</summary>
        /// <param name="name">The constraint name.</param>
        /// <param name="define">Declares its conditions.</param>
        /// <returns>This builder.</returns>
        public PrimitiveBuilder Condition(string name, Action<ConditionListBuilder> define)
        {
            _owner.EnsureNotBuilt();
            var constraint = Constraint.Named(name, define);
            _owner.ConstraintRegistrations.Add(constraint);
            _declaration.Preconditions.Add(DomainAssembler.Reference<Constraint>.To(constraint));
            return this;
        }

        /// <summary>Adds an effect set object (form 1 or 2).</summary>
        /// <param name="effectSet">The effect set.</param>
        /// <returns>This builder.</returns>
        public PrimitiveBuilder Effect(EffectSet effectSet)
        {
            _owner.EnsureNotBuilt();
            _declaration.Effects.Add(DomainAssembler.Reference<EffectSet>.To(
                effectSet ?? throw new ArgumentNullException(nameof(effectSet))));
            return this;
        }

        /// <summary>Adds an effect set by name, resolved at Build (form 4).</summary>
        /// <param name="effectSetName">The effect set name.</param>
        /// <returns>This builder.</returns>
        public PrimitiveBuilder Effect(string effectSetName)
        {
            _owner.EnsureNotBuilt();
            _declaration.Effects.Add(DomainAssembler.Reference<EffectSet>.Named(
                DomainBuilder.RequireName(effectSetName, nameof(effectSetName))));
            return this;
        }

        /// <summary>Defines a named effect set inline and adds it (form 3).</summary>
        /// <param name="name">The effect set name.</param>
        /// <param name="type">When the set applies.</param>
        /// <param name="define">Declares its effects.</param>
        /// <returns>This builder.</returns>
        public PrimitiveBuilder Effect(string name, EffectType type, Action<EffectListBuilder> define)
        {
            _owner.EnsureNotBuilt();
            var effectSet = EffectSet.Named(name, type, define);
            _owner.EffectSetRegistrations.Add(effectSet);
            _declaration.Effects.Add(DomainAssembler.Reference<EffectSet>.To(effectSet));
            return this;
        }

        /// <summary>Returns to the method builder.</summary>
        /// <returns>The method builder.</returns>
        public MethodBuilder End()
        {
            _owner.EnsureNotBuilt();
            return _parent;
        }
    }
}
