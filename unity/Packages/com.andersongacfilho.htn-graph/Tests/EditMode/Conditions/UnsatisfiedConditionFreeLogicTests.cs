namespace HtnGraph.Tests.Conditions
{
    using System;
    using HtnGraph.Conditions;
    using NUnit.Framework;

    /// <summary>Tests of report entries for free logic (#59).</summary>
    public class UnsatisfiedConditionFreeLogicTests
    {
        /// <summary>A data constraint needs its condition.</summary>
        [Test]
        public void Constructor_NullConditionForDataConstraint_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new UnsatisfiedCondition(new Constraint("x"), null, null));
        }

        /// <summary>A free-logic constraint has none.</summary>
        [Test]
        public void Constructor_NullConditionForOpaqueConstraint_IsAllowed()
        {
            Assert.That(new UnsatisfiedCondition(Constraint.Custom("x", s => false), null, null).IsOpaque, Is.True);
        }

        /// <summary>An opaque entry has no missing key.</summary>
        [Test]
        public void IsKeyMissing_OpaqueEntry_IsFalse()
        {
            Assert.That(new UnsatisfiedCondition(Constraint.Custom("x", s => false), null, null).IsKeyMissing, Is.False);
        }

        /// <summary>The text names the constraint and the origin.</summary>
        [Test]
        public void ToString_OpaqueEntry_NamesConstraintAndOrigin()
        {
            var entry = new UnsatisfiedCondition(Constraint.Custom("Has A or B", s => false, "/x/Domain.cs", 42), null, null);

            Assert.That(entry.ToString(), Is.EqualTo("Has A or B: free logic not satisfied (lambda at Domain.cs:42)"));
        }
    }
}
