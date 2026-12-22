namespace HtnGraph.Domain
{
    using System.Collections.Generic;

    /// <summary>Reports every primitive whose action ID the catalog does not know (Error).</summary>
    internal sealed class UnregisteredActionRule : IDomainValidationRule
    {
        private readonly IActionIdCatalog _catalog;

        public UnregisteredActionRule(IActionIdCatalog catalog)
        {
            _catalog = catalog;
        }

        public void Check(Domain domain, ICollection<ValidationIssue> issues)
        {
            foreach (var primitive in domain.Primitives)
            {
                if (primitive.ActionId != null && !_catalog.Contains(primitive.ActionId))
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Error,
                        ValidationCodes.UnregisteredAction,
                        ValidationElementKind.Primitive,
                        primitive.Id,
                        "Primitive '" + primitive.Id + "' uses action '" + primitive.ActionId + "', which is not registered."));
                }
            }
        }
    }
}
