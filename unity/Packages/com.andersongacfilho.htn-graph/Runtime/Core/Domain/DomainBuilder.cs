namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.Execution;

    /// <summary>Fluent, single-use builder of a Domain.</summary>
    public sealed class DomainBuilder
    {
        private readonly HashSet<Domain> _includedSources = new HashSet<Domain>();
        private readonly Dictionary<string, Domain> _includedById = new Dictionary<string, Domain>(StringComparer.Ordinal);
        private bool _isBuilt;

        /// <summary>Starts a domain; id defaults to StableId.FromName(name).</summary>
        /// <param name="name">Display name of the domain.</param>
        /// <param name="id">Stable domain ID, or null to derive it from the name.</param>
        /// <exception cref="ArgumentNullException">name is null.</exception>
        /// <exception cref="ArgumentException">name is blank.</exception>
        public DomainBuilder(string name, string id = null)
        {
            Name = RequireName(name, nameof(name));
            ExplicitId = id?.Trim();
        }

        internal string Name { get; }

        internal string ExplicitId { get; }

        internal List<DomainAssembler.CompoundDeclaration> Compounds { get; } =
            new List<DomainAssembler.CompoundDeclaration>();

        internal List<DomainAssembler.PrimitiveDeclaration> Primitives { get; } =
            new List<DomainAssembler.PrimitiveDeclaration>();

        internal List<Constraint> ConstraintRegistrations { get; } = new List<Constraint>();

        internal List<EffectSet> EffectSetRegistrations { get; } = new List<EffectSet>();

        internal List<DomainAssembler.IncludedDomain> Includes { get; } = new List<DomainAssembler.IncludedDomain>();

        internal List<string> PendingProblems { get; } = new List<string>();

        internal List<InlineActionDefinition> InlineActionList { get; } = new List<InlineActionDefinition>();

        /// <summary>Lambda actions bound with PrimitiveBuilder.Do(tick); filled by a successful Build, empty before.</summary>
        public IReadOnlyList<InlineActionDefinition> InlineActions => InlineActionList;

        /// <summary>Registers a constraint for references by name.</summary>
        /// <param name="constraint">The constraint.</param>
        /// <returns>This builder.</returns>
        public DomainBuilder AddConstraint(Constraint constraint)
        {
            EnsureNotBuilt();
            ConstraintRegistrations.Add(constraint ?? throw new ArgumentNullException(nameof(constraint)));
            return this;
        }

        /// <summary>Registers every constraint of a library for references by name.</summary>
        /// <param name="library">The library.</param>
        /// <returns>This builder.</returns>
        public DomainBuilder AddConstraints(ConstraintLibrary library)
        {
            EnsureNotBuilt();
            ConstraintRegistrations.AddRange((library ?? throw new ArgumentNullException(nameof(library))).Constraints);
            return this;
        }

        /// <summary>Registers an effect set for references by name.</summary>
        /// <param name="effectSet">The effect set.</param>
        /// <returns>This builder.</returns>
        public DomainBuilder AddEffectSet(EffectSet effectSet)
        {
            EnsureNotBuilt();
            EffectSetRegistrations.Add(effectSet ?? throw new ArgumentNullException(nameof(effectSet)));
            return this;
        }

        /// <summary>Registers every effect set of a library for references by name.</summary>
        /// <param name="library">The library.</param>
        /// <returns>This builder.</returns>
        public DomainBuilder AddEffectSets(EffectLibrary library)
        {
            EnsureNotBuilt();
            EffectSetRegistrations.AddRange((library ?? throw new ArgumentNullException(nameof(library))).EffectSets);
            return this;
        }

        /// <summary>Declares a compound task; id defaults to StableId.FromName(name).</summary>
        /// <param name="name">Display name of the compound.</param>
        /// <param name="id">Stable task ID, or null to derive it from the name.</param>
        /// <returns>The builder of the compound.</returns>
        public CompoundBuilder Compound(string name, string id = null)
        {
            EnsureNotBuilt();
            var declaration = new DomainAssembler.CompoundDeclaration(RequireName(name, nameof(name)), id?.Trim());
            Compounds.Add(declaration);
            return new CompoundBuilder(this, declaration);
        }

        /// <summary>Includes every element of another domain under qualified IDs and names.</summary>
        /// <param name="other">The domain to include; it is not modified.</param>
        /// <returns>This builder.</returns>
        public DomainBuilder Include(Domain other)
        {
            EnsureNotBuilt();
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            if (!_includedSources.Add(other))
            {
                return this;
            }

            if (_includedById.ContainsKey(other.Id))
            {
                PendingProblems.Add("Two included domains share the ID '" + other.Id + "'");
                return this;
            }

            _includedById.Add(other.Id, other);
            var clone = DomainAssembler.Clone(other);
            Includes.Add(clone);
            ConstraintRegistrations.AddRange(clone.Constraints);
            EffectSetRegistrations.AddRange(clone.EffectSets);
            return this;
        }

        /// <summary>Resolves every reference and builds the domain.</summary>
        /// <returns>The domain.</returns>
        /// <exception cref="DomainDefinitionException">Any builder or domain problem, all listed.</exception>
        /// <exception cref="InvalidOperationException">Build was already called.</exception>
        public Domain Build()
        {
            EnsureNotBuilt();
            _isBuilt = true;
            return DomainAssembler.Assemble(this);
        }

        internal static string RequireName(string name, string parameterName)
        {
            if (name == null)
            {
                throw new ArgumentNullException(parameterName);
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Name must not be blank", parameterName);
            }

            return name.Trim();
        }

        internal void EnsureNotBuilt()
        {
            if (_isBuilt)
            {
                throw new InvalidOperationException("The builder has already built its domain");
            }
        }
    }
}
