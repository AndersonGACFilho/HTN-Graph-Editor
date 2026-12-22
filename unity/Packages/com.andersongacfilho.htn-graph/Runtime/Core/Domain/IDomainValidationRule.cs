namespace HtnGraph.Domain
{
    using System.Collections.Generic;

    /// <summary>One validation rule over a built domain.</summary>
    public interface IDomainValidationRule
    {
        /// <summary>Appends the issues this rule finds, in a deterministic order.</summary>
        /// <param name="domain">The domain to check.</param>
        /// <param name="issues">The collection to append to.</param>
        void Check(Domain domain, ICollection<ValidationIssue> issues);
    }
}
