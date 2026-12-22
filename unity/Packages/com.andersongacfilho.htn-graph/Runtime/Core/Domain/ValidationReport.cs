namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;

    /// <summary>Immutable ordered list of validation issues.</summary>
    public sealed class ValidationReport
    {
        /// <summary>Creates a report; issues are ordered by severity, keeping the given order within a severity.</summary>
        /// <param name="issues">The issues.</param>
        /// <exception cref="ArgumentNullException">issues or an element is null.</exception>
        public ValidationReport(IEnumerable<ValidationIssue> issues)
        {
            if (issues == null)
            {
                throw new ArgumentNullException(nameof(issues));
            }

            var list = new List<ValidationIssue>();
            foreach (var issue in issues)
            {
                list.Add(issue ?? throw new ArgumentNullException(nameof(issues), "An issue is null"));
            }

            var ordered = list.Where(i => i.Severity == ValidationSeverity.Error)
                .Concat(list.Where(i => i.Severity == ValidationSeverity.Warning))
                .Concat(list.Where(i => i.Severity == ValidationSeverity.Info))
                .ToArray();
            Issues = new ReadOnlyCollection<ValidationIssue>(ordered);
        }

        /// <summary>A report with no issue.</summary>
        public static ValidationReport Empty { get; } = new ValidationReport(Array.Empty<ValidationIssue>());

        /// <summary>Issues, errors first, then warnings, then infos.</summary>
        public IReadOnlyList<ValidationIssue> Issues { get; }

        /// <summary>Whether there is at least one error.</summary>
        public bool HasErrors => Count(ValidationSeverity.Error) > 0;

        /// <summary>True when there is no error (warnings and infos allowed).</summary>
        public bool IsValid => !HasErrors;

        /// <summary>Number of issues with the given severity.</summary>
        /// <param name="severity">The severity.</param>
        /// <returns>The count.</returns>
        public int Count(ValidationSeverity severity)
        {
            return Issues.Count(issue => issue.Severity == severity);
        }

        /// <summary>Issues pointing at the given element.</summary>
        /// <param name="kind">The element kind.</param>
        /// <param name="elementId">The element ID (ordinal).</param>
        /// <returns>The matching issues, in report order.</returns>
        public IReadOnlyList<ValidationIssue> For(ValidationElementKind kind, string elementId)
        {
            return Issues.Where(issue => issue.ElementKind == kind
                && string.Equals(issue.ElementId, elementId, StringComparison.Ordinal)).ToList();
        }

        /// <summary>New report with the issues of both, this report's first within each severity.</summary>
        /// <param name="other">The other report.</param>
        /// <returns>The merged report.</returns>
        /// <exception cref="ArgumentNullException">other is null.</exception>
        public ValidationReport Merge(ValidationReport other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            return new ValidationReport(Issues.Concat(other.Issues));
        }

        /// <summary>One issue per line; "No issues." when empty.</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return Issues.Count == 0 ? "No issues." : string.Join("\n", Issues);
        }
    }
}
