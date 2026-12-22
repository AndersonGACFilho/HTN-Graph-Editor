namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;

    /// <summary>Reports every method whose ID prefix is not its compound's ID (Warning).</summary>
    internal sealed class MethodIdPrefixRule : IDomainValidationRule
    {
        public void Check(Domain domain, ICollection<ValidationIssue> issues)
        {
            foreach (var method in domain.Methods)
            {
                var prefix = method.Id.Substring(0, method.Id.LastIndexOf('.'));
                var owner = domain.GetOwner(method);
                if (!string.Equals(prefix, owner.Id, StringComparison.Ordinal))
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Warning,
                        ValidationCodes.MethodIdPrefixMismatch,
                        ValidationElementKind.Method,
                        method.Id,
                        "Method '" + method.Id + "' belongs to compound '" + owner.Id + "' but its ID prefix is '" + prefix + "'."));
                }
            }
        }
    }
}
