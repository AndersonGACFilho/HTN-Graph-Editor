namespace HtnGraph.Tests.Domain
{
    using System;
    using HtnGraph.Domain;
    using NUnit.Framework;

    /// <summary>Tests of a single validation issue.</summary>
    public class ValidationIssueTests
    {
        /// <summary>A blank code is rejected.</summary>
        [Test]
        public void Constructor_BlankCode_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new ValidationIssue(ValidationSeverity.Error, " ", ValidationElementKind.Domain, "d", "m"));
        }

        /// <summary>The text starts with severity and code.</summary>
        [Test]
        public void ToString_Warning_StartsWithSeverityAndCode()
        {
            var issue = new ValidationIssue(ValidationSeverity.Warning, ValidationCodes.MethodIdPrefixMismatch, ValidationElementKind.Method, "attack.fire", "message");

            Assert.That(issue.ToString(), Is.EqualTo("Warning [method-id-prefix-mismatch] Method attack.fire: message"));
        }
    }
}
