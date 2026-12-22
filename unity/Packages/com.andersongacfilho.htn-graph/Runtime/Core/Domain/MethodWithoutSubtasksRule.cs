namespace HtnGraph.Domain
{
    using System.Collections.Generic;

    /// <summary>Reports every method with no subtasks (Info).</summary>
    internal sealed class MethodWithoutSubtasksRule : IDomainValidationRule
    {
        public void Check(Domain domain, ICollection<ValidationIssue> issues)
        {
            foreach (var method in domain.Methods)
            {
                if (method.Subtasks.Count == 0)
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Info,
                        ValidationCodes.MethodWithoutSubtasks,
                        ValidationElementKind.Method,
                        method.Id,
                        "Method '" + method.Id + "' has no subtasks (intentional for an already-satisfied case such as already_has_key)."));
                }
            }
        }
    }
}
