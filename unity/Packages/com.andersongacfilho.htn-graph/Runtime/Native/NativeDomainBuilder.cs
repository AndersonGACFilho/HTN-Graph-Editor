namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;

    /// <summary>
    /// Fluent, single-use builder of a <see cref="NativeDomain"/>, the native core's mirror of the C#
    /// core's <c>DomainBuilder</c>: the same calls record the same declarations, and building gives
    /// the same IDs, order, problems and messages. Constraints and effect sets are C# core data objects,
    /// native free-logic classes (<see cref="NativeConstraintBase"/>, <see cref="NativeEffectBase"/>),
    /// inline definitions or names. Dispose it when it is not built, or when building failed.
    /// </summary>
    public sealed class NativeDomainBuilder : IDisposable
    {
        private bool _handedOut;

        /// <summary>Starts a domain; id defaults to the ID derived from the name.</summary>
        /// <param name="name">Display name of the domain.</param>
        /// <param name="id">Stable domain ID, or null to derive it from the name.</param>
        /// <exception cref="ArgumentNullException">name is null.</exception>
        /// <exception cref="ArgumentException">name is blank.</exception>
        public NativeDomainBuilder(string name, string id = null)
        {
            Domain = new NativeDomain(name, id);
        }

        internal NativeDomain Domain { get; }

        /// <summary>Interns a world state key of the domain being built (for free logic that reads key ids).</summary>
        /// <param name="name">Key name.</param>
        /// <returns>The key id.</returns>
        public int InternKey(string name)
        {
            return Domain.InternKey(name);
        }

        /// <summary>Registers a C# core data constraint for references by name.</summary>
        /// <param name="constraint">The constraint.</param>
        /// <returns>This builder.</returns>
        public NativeDomainBuilder AddConstraint(Constraint constraint)
        {
            Domain.EnsureNotBuilt();
            Domain.RegisterConstraint(Domain.ConstraintObject(constraint));
            return this;
        }

        /// <summary>Registers every constraint of a C# core library for references by name.</summary>
        /// <param name="library">The library.</param>
        /// <returns>This builder.</returns>
        public NativeDomainBuilder AddConstraints(ConstraintLibrary library)
        {
            Domain.EnsureNotBuilt();
            foreach (var constraint in (library ?? throw new ArgumentNullException(nameof(library))).Constraints)
            {
                Domain.RegisterConstraint(Domain.ConstraintObject(constraint));
            }

            return this;
        }

        /// <summary>Registers a free-logic constraint class (the equivalent of <c>AddConstraint(Constraint.FromClass(logic))</c>).</summary>
        /// <param name="logic">The constraint class instance.</param>
        /// <returns>This builder.</returns>
        public NativeDomainBuilder AddConstraint(NativeConstraintBase logic)
        {
            var created = Domain.NewConstraintClass(logic);
            Domain.EnsureNotBuilt();
            Domain.RegisterConstraint(created);
            return this;
        }

        /// <summary>Registers a free-logic constraint function (the equivalent of <c>AddConstraint(Constraint.Custom(...))</c>).</summary>
        /// <param name="name">Free-text name.</param>
        /// <param name="check">Reads the state and tells whether the constraint holds.</param>
        /// <param name="sourceFile">Filled by the compiler with the caller's file.</param>
        /// <param name="sourceLine">Filled by the compiler with the caller's line.</param>
        /// <returns>This builder.</returns>
        public NativeDomainBuilder AddCustomConstraint(
            string name, Func<NativeStateView, bool> check, [CallerFilePath] string sourceFile = "", [CallerLineNumber] int sourceLine = 0)
        {
            var created = Domain.NewCustomConstraint(name, check, sourceFile, sourceLine);
            Domain.EnsureNotBuilt();
            Domain.RegisterConstraint(created);
            return this;
        }

        /// <summary>Registers a C# core data effect set for references by name.</summary>
        /// <param name="effectSet">The effect set.</param>
        /// <returns>This builder.</returns>
        public NativeDomainBuilder AddEffectSet(EffectSet effectSet)
        {
            Domain.EnsureNotBuilt();
            Domain.RegisterEffectSet(Domain.EffectSetObject(effectSet));
            return this;
        }

        /// <summary>Registers every effect set of a C# core library for references by name.</summary>
        /// <param name="library">The library.</param>
        /// <returns>This builder.</returns>
        public NativeDomainBuilder AddEffectSets(EffectLibrary library)
        {
            Domain.EnsureNotBuilt();
            foreach (var effectSet in (library ?? throw new ArgumentNullException(nameof(library))).EffectSets)
            {
                Domain.RegisterEffectSet(Domain.EffectSetObject(effectSet));
            }

            return this;
        }

        /// <summary>Registers a free-logic effect set class (the equivalent of <c>AddEffectSet(EffectSet.FromClass(logic))</c>).</summary>
        /// <param name="logic">The effect class instance.</param>
        /// <returns>This builder.</returns>
        public NativeDomainBuilder AddEffectSet(NativeEffectBase logic)
        {
            var created = Domain.NewEffectSetClass(logic);
            Domain.EnsureNotBuilt();
            Domain.RegisterEffectSet(created);
            return this;
        }

        /// <summary>Registers a free-logic effect set function (the equivalent of <c>AddEffectSet(EffectSet.Custom(...))</c>).</summary>
        /// <param name="name">Free-text name.</param>
        /// <param name="type">When the set applies.</param>
        /// <param name="apply">Changes the state through the writer.</param>
        /// <param name="sourceFile">Filled by the compiler with the caller's file.</param>
        /// <param name="sourceLine">Filled by the compiler with the caller's line.</param>
        /// <returns>This builder.</returns>
        public NativeDomainBuilder AddCustomEffectSet(
            string name, EffectType type, Action<NativeStateWriter> apply, [CallerFilePath] string sourceFile = "", [CallerLineNumber] int sourceLine = 0)
        {
            var created = Domain.NewCustomEffectSet(name, type, apply, sourceFile, sourceLine);
            Domain.EnsureNotBuilt();
            Domain.RegisterEffectSet(created);
            return this;
        }

        /// <summary>Declares a compound task; id defaults to the ID derived from the name.</summary>
        /// <param name="name">Display name of the compound.</param>
        /// <param name="id">Stable task ID, or null to derive it from the name.</param>
        /// <returns>The builder of the compound.</returns>
        public NativeCompoundBuilder Compound(string name, string id = null)
        {
            Domain.EnsureNotBuilt();
            return new NativeCompoundBuilder(this, Domain.DeclareCompound(name, id));
        }

        /// <summary>Includes every element of another native domain under qualified IDs and names (it is built first).</summary>
        /// <param name="other">The domain to include; it is not modified.</param>
        /// <returns>This builder.</returns>
        public NativeDomainBuilder Include(NativeDomain other)
        {
            Domain.EnsureNotBuilt();
            Domain.Include(other);
            return this;
        }

        /// <summary>
        /// Builds the native counterpart of a C# core domain with the same IDs, names, conditions and effects:
        /// every compound in the domain's order with its methods, preconditions, invariants and subtasks, each
        /// primitive declared at its first use with its action, preconditions and effect sets. The caller owns it.
        /// </summary>
        /// <param name="domain">The C# core domain.</param>
        /// <returns>The native domain.</returns>
        /// <exception cref="ArgumentNullException">domain is null.</exception>
        /// <exception cref="NotSupportedException">The domain holds C# free logic, which cannot run in the native core.</exception>
        public static NativeDomain BuildFrom(HtnGraph.Domain.Domain domain)
        {
            if (domain == null)
            {
                throw new ArgumentNullException(nameof(domain));
            }

            using var builder = new NativeDomainBuilder(domain.Name, domain.Id);
            var declared = new HashSet<string>(StringComparer.Ordinal);
            foreach (var compound in domain.Compounds)
            {
                var compoundBuilder = builder.Compound(compound.Name, compound.Id);
                if (compound.IsBehavior)
                {
                    compoundBuilder.Behavior();
                }

                foreach (var method in compound.Methods)
                {
                    var methodBuilder = compoundBuilder.Method(method.Name, method.Id);
                    foreach (var precondition in method.Preconditions)
                    {
                        methodBuilder.Condition(precondition);
                    }

                    foreach (var invariant in method.Invariants)
                    {
                        methodBuilder.Invariant(invariant);
                    }

                    foreach (var subtask in method.Subtasks)
                    {
                        AddSubtask(methodBuilder, subtask, declared);
                    }
                }
            }

            return builder.Build();
        }

        /// <summary>Resolves every reference and builds the domain; the caller owns it.</summary>
        /// <returns>The domain.</returns>
        /// <exception cref="DomainDefinitionException">Any builder or domain problem, all listed.</exception>
        /// <exception cref="InvalidOperationException">Build was already called.</exception>
        public NativeDomain Build()
        {
            Domain.Build();
            _handedOut = true;
            return Domain;
        }

        private static void AddSubtask(NativeMethodBuilder methodBuilder, ITask subtask, HashSet<string> declared)
        {
            if (subtask is CompoundTask compound)
            {
                methodBuilder.Call(compound.Id);
                return;
            }

            var primitive = (PrimitiveTask)subtask;
            if (!declared.Add(primitive.Id))
            {
                methodBuilder.UsePrimitive(primitive.Id);
                return;
            }

            var primitiveBuilder = methodBuilder.Action(primitive.Name, primitive.Id);
            if (primitive.ActionId != null)
            {
                primitiveBuilder.Do(primitive.ActionId);
            }

            foreach (var precondition in primitive.Preconditions)
            {
                primitiveBuilder.Condition(precondition);
            }

            foreach (var effectSet in primitive.Effects)
            {
                primitiveBuilder.Effect(effectSet);
            }
        }

        /// <summary>Releases the native builder and its domain unless Build handed the domain out.</summary>
        public void Dispose()
        {
            if (!_handedOut)
            {
                Domain.Dispose();
            }
        }
    }
}
