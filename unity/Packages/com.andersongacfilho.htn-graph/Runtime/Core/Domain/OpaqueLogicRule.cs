namespace HtnGraph.Domain
{
    using System.Collections.Generic;

    /// <summary>Reports every free-logic constraint and effect set (Info): data-based tools cannot see inside them.</summary>
    internal sealed class OpaqueLogicRule : IDomainValidationRule
    {
        public void Check(Domain domain, ICollection<ValidationIssue> issues)
        {
            foreach (var constraint in domain.Constraints.Constraints)
            {
                if (constraint.IsOpaque)
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Info,
                        ValidationCodes.OpaqueLogic,
                        ValidationElementKind.Constraint,
                        constraint.Name,
                        "Constraint '" + constraint.Name + "' is free logic (" + constraint.Origin + "); its conditions are opaque to the graph, HDDL export and learning features."));
                }
            }

            foreach (var effectSet in domain.EffectSets.EffectSets)
            {
                if (effectSet.IsOpaque)
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Info,
                        ValidationCodes.OpaqueLogic,
                        ValidationElementKind.EffectSet,
                        effectSet.Name,
                        "Effect set '" + effectSet.Name + "' is free logic (" + effectSet.Origin + "); its effects are opaque to the graph, HDDL export, learning features and the invariant check."));
                }
            }
        }
    }
}
