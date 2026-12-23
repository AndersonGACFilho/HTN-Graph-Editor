namespace HtnGraph.Native
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;

    /// <summary>Declares the action, preconditions and effects of one primitive task (the mirror of <c>PrimitiveBuilder</c>).</summary>
    public sealed class NativePrimitiveBuilder
    {
        private readonly NativeDomainBuilder _owner;
        private readonly NativeMethodBuilder _parent;
        private readonly int _primitive;

        internal NativePrimitiveBuilder(NativeDomainBuilder owner, NativeMethodBuilder parent, int primitive)
        {
            _owner = owner;
            _parent = parent;
            _primitive = primitive;
        }

        private NativeDomain Domain => _owner.Domain;

        /// <summary>Binds the action by its stable action ID.</summary>
        /// <param name="actionId">The action ID.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="InvalidOperationException">An action is already bound.</exception>
        public NativePrimitiveBuilder Do(string actionId)
        {
            Domain.EnsureNotBuilt();
            Domain.Do(_primitive, actionId);
            return this;
        }

        /// <summary>Adds a C# core data constraint as a precondition.</summary>
        /// <param name="constraint">The constraint.</param>
        /// <returns>This builder.</returns>
        public NativePrimitiveBuilder Condition(Constraint constraint)
        {
            Domain.EnsureNotBuilt();
            Domain.PrimitiveCondition(_primitive, Domain.ConstraintObject(constraint));
            return this;
        }

        /// <summary>Adds a free-logic class as a precondition.</summary>
        /// <param name="logic">The constraint class instance.</param>
        /// <returns>This builder.</returns>
        public NativePrimitiveBuilder Condition(NativeConstraintBase logic)
        {
            Domain.PrimitiveCondition(_primitive, Domain.NewConstraintClass(logic));
            return this;
        }

        /// <summary>Adds a precondition by constraint name, resolved when building.</summary>
        /// <param name="constraintName">The constraint name.</param>
        /// <returns>This builder.</returns>
        public NativePrimitiveBuilder Condition(string constraintName)
        {
            Domain.EnsureNotBuilt();
            Domain.PrimitiveConditionNamed(_primitive, constraintName);
            return this;
        }

        /// <summary>Defines a named constraint inline, registers it and adds it as a precondition.</summary>
        /// <param name="name">The constraint name.</param>
        /// <param name="define">Declares its conditions.</param>
        /// <returns>This builder.</returns>
        public NativePrimitiveBuilder Condition(string name, Action<NativeConditionListBuilder> define)
        {
            Domain.EnsureNotBuilt();
            var created = Domain.NewConstraint(name, define);
            Domain.RegisterConstraint(created);
            Domain.PrimitiveCondition(_primitive, created);
            return this;
        }

        /// <summary>Adds a C# core data effect set.</summary>
        /// <param name="effectSet">The effect set.</param>
        /// <returns>This builder.</returns>
        public NativePrimitiveBuilder Effect(EffectSet effectSet)
        {
            Domain.EnsureNotBuilt();
            Domain.PrimitiveEffect(_primitive, Domain.EffectSetObject(effectSet));
            return this;
        }

        /// <summary>Adds a free-logic class as an effect set.</summary>
        /// <param name="logic">The effect class instance.</param>
        /// <returns>This builder.</returns>
        public NativePrimitiveBuilder Effect(NativeEffectBase logic)
        {
            Domain.PrimitiveEffect(_primitive, Domain.NewEffectSetClass(logic));
            return this;
        }

        /// <summary>Adds an effect set by name, resolved when building.</summary>
        /// <param name="effectSetName">The effect set name.</param>
        /// <returns>This builder.</returns>
        public NativePrimitiveBuilder Effect(string effectSetName)
        {
            Domain.EnsureNotBuilt();
            Domain.PrimitiveEffectNamed(_primitive, effectSetName);
            return this;
        }

        /// <summary>Defines a named effect set inline, registers it and adds it.</summary>
        /// <param name="name">The effect set name.</param>
        /// <param name="type">When the set applies.</param>
        /// <param name="define">Declares its effects.</param>
        /// <returns>This builder.</returns>
        public NativePrimitiveBuilder Effect(string name, EffectType type, Action<NativeEffectListBuilder> define)
        {
            Domain.EnsureNotBuilt();
            var created = Domain.NewEffectSet(name, type, define);
            Domain.RegisterEffectSet(created);
            Domain.PrimitiveEffect(_primitive, created);
            return this;
        }

        /// <summary>Returns to the method builder.</summary>
        /// <returns>The method builder.</returns>
        public NativeMethodBuilder End()
        {
            Domain.EnsureNotBuilt();
            return _parent;
        }
    }
}
