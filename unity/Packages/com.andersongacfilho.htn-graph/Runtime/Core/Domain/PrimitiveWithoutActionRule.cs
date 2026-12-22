namespace HtnGraph.Domain
{
    using System.Collections.Generic;

    /// <summary>Reports every primitive with no action bound (Error).</summary>
    internal sealed class PrimitiveWithoutActionRule : IDomainValidationRule
    {
        public void Check(Domain domain, ICollection<ValidationIssue> issues)
        {
            foreach (var primitive in domain.Primitives)
            {
                if (primitive.ActionId == null)
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Error,
                        ValidationCodes.PrimitiveWithoutAction,
                        ValidationElementKind.Primitive,
                        primitive.Id,
                        "Primitive '" + primitive.Id + "' has no action."));
                }
            }
        }
    }
}
