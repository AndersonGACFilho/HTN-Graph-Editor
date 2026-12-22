namespace HtnGraph.Tests.Domain
{
    using System.Linq;
    using HtnGraph.Domain;
    using NUnit.Framework;

    /// <summary>Tests of the validation report: ordering, counts, lookup and merge.</summary>
    public class ValidationReportTests
    {
        /// <summary>Errors come first.</summary>
        [Test]
        public void Constructor_MixedSeverities_OrdersErrorsFirst()
        {
            var report = new ValidationReport(new[] { Issue(ValidationSeverity.Info, "i"), Issue(ValidationSeverity.Warning, "w"), Issue(ValidationSeverity.Error, "e") });

            Assert.That(report.Issues.Select(i => i.Code), Is.EqualTo(new[] { "e", "w", "i" }));
        }

        /// <summary>The given order is kept within a severity.</summary>
        [Test]
        public void Constructor_SameSeverity_KeepsGivenOrder()
        {
            var report = new ValidationReport(new[] { Issue(ValidationSeverity.Warning, "b"), Issue(ValidationSeverity.Warning, "a") });

            Assert.That(report.Issues.Select(i => i.Code), Is.EqualTo(new[] { "b", "a" }));
        }

        /// <summary>Warnings are not errors.</summary>
        [Test]
        public void HasErrors_OnlyWarnings_IsFalse()
        {
            Assert.That(new ValidationReport(new[] { Issue(ValidationSeverity.Warning, "w") }).HasErrors, Is.False);
        }

        /// <summary>Infos keep a report valid.</summary>
        [Test]
        public void IsValid_OnlyInfos_IsTrue()
        {
            Assert.That(new ValidationReport(new[] { Issue(ValidationSeverity.Info, "i") }).IsValid, Is.True);
        }

        /// <summary>Count counts one severity.</summary>
        [Test]
        public void Count_Warnings_CountsOnlyWarnings()
        {
            var report = new ValidationReport(new[] { Issue(ValidationSeverity.Warning, "w"), Issue(ValidationSeverity.Error, "e"), Issue(ValidationSeverity.Warning, "x") });

            Assert.That(report.Count(ValidationSeverity.Warning), Is.EqualTo(2));
        }

        /// <summary>For returns the issues of one element.</summary>
        [Test]
        public void For_ElementKindAndId_ReturnsMatchingIssues()
        {
            var report = new ValidationReport(new[]
            {
                new ValidationIssue(ValidationSeverity.Warning, "a", ValidationElementKind.Method, "attack.fire", "m"),
                new ValidationIssue(ValidationSeverity.Warning, "b", ValidationElementKind.Compound, "attack.fire", "m"),
            });

            Assert.That(report.For(ValidationElementKind.Method, "attack.fire").Single().Code, Is.EqualTo("a"));
        }

        /// <summary>Merge keeps this report's issues first within each severity.</summary>
        [Test]
        public void Merge_TwoReports_KeepsThisReportFirstWithinSeverity()
        {
            var first = new ValidationReport(new[] { Issue(ValidationSeverity.Warning, "first") });
            var second = new ValidationReport(new[] { Issue(ValidationSeverity.Warning, "second"), Issue(ValidationSeverity.Error, "error") });

            Assert.That(first.Merge(second).Issues.Select(i => i.Code), Is.EqualTo(new[] { "error", "first", "second" }));
        }

        /// <summary>An empty report says so.</summary>
        [Test]
        public void ToString_Empty_IsNoIssues()
        {
            Assert.That(ValidationReport.Empty.ToString(), Is.EqualTo("No issues."));
        }

        /// <summary>The empty report has no issues.</summary>
        [Test]
        public void Empty_Issues_IsEmpty()
        {
            Assert.That(ValidationReport.Empty.Issues, Is.Empty);
        }

        private static ValidationIssue Issue(ValidationSeverity severity, string code)
        {
            return new ValidationIssue(severity, code, ValidationElementKind.Domain, "d", "message");
        }
    }
}
