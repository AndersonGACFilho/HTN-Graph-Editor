namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>Reports each key tested by both a precondition and an invariant of one method (Warning).</summary>
    internal sealed class PreconditionInvariantSameKeyRule : IDomainValidationRule
    {
        public void Check(Domain domain, ICollection<ValidationIssue> issues)
        {
            foreach (var method in domain.Methods)
            {
                var invariantKeys = new HashSet<string>(
                    method.Invariants.SelectMany(c => c.Conditions).Select(c => c.Key), StringComparer.Ordinal);
                var reported = new HashSet<string>(StringComparer.Ordinal);
                foreach (var condition in method.Preconditions.SelectMany(c => c.Conditions))
                {
                    if (invariantKeys.Contains(condition.Key) && reported.Add(condition.Key))
                    {
                        issues.Add(new ValidationIssue(
                            ValidationSeverity.Warning,
                            ValidationCodes.PreconditionInvariantSameKey,
                            ValidationElementKind.Method,
                            method.Id,
                            "Method '" + method.Id + "' tests key '" + condition.Key
                                + "' in a precondition and in an invariant; both are evaluated (the spec keeps only the invariant)."));
                    }
                }
            }
        }
    }
}
