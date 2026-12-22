namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;

    /// <summary>Runs the built-in rules, then any additional rules, over a built domain.</summary>
    public sealed class DomainValidator
    {
        private readonly IDomainValidationRule[] _rules;

        /// <summary>Creates a validator; without a catalog the action-registration rule is skipped.</summary>
        /// <param name="actionCatalog">Registered action IDs, or null.</param>
        /// <param name="additionalRules">Rules run after the built-in ones, or null.</param>
        /// <exception cref="ArgumentNullException">An additional rule is null.</exception>
        public DomainValidator(
            IActionIdCatalog actionCatalog = null, IEnumerable<IDomainValidationRule> additionalRules = null)
        {
            var rules = new List<IDomainValidationRule> { new PrimitiveWithoutActionRule() };
            if (actionCatalog != null)
            {
                rules.Add(new UnregisteredActionRule(actionCatalog));
            }

            rules.Add(new MethodIdPrefixRule());
            rules.Add(new PreconditionInvariantSameKeyRule());
            rules.Add(new MethodWithoutSubtasksRule());
            rules.Add(new InvariantWrittenInSubtreeRule());
            rules.Add(new UnguardedRecursionRule());
            rules.Add(new OpaqueLogicRule());
            foreach (var rule in additionalRules ?? Array.Empty<IDomainValidationRule>())
            {
                rules.Add(rule ?? throw new ArgumentNullException(nameof(additionalRules), "A rule is null"));
            }

            _rules = rules.ToArray();
        }

        /// <summary>Validates the domain; never throws for domain content.</summary>
        /// <param name="domain">The domain.</param>
        /// <returns>The report.</returns>
        /// <exception cref="ArgumentNullException">domain is null.</exception>
        public ValidationReport Validate(Domain domain)
        {
            if (domain == null)
            {
                throw new ArgumentNullException(nameof(domain));
            }

            var issues = new List<ValidationIssue>();
            foreach (var rule in _rules)
            {
                rule.Check(domain, issues);
            }

            return new ValidationReport(issues);
        }
    }
}
