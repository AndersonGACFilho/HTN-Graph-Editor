namespace HtnGraph.Tests.Conditions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using NUnit.Framework;

    /// <summary>Tests of the constraint library addressed by name.</summary>
    public class ConstraintLibraryTests
    {
        /// <summary>Two constraints with the same name are rejected.</summary>
        [Test]
        public void Constructor_DuplicateName_ThrowsArgumentException()
        {
            var constraints = new[]
            {
                Constraint.Named("Ready", c => c.Is("a", 1)),
                Constraint.Named("Ready", c => c.Is("b", 2)),
            };

            Assert.Throws<ArgumentException>(() => new ConstraintLibrary(constraints));
        }

        /// <summary>Even equal constraints may not share a name.</summary>
        [Test]
        public void Constructor_EqualDuplicate_ThrowsArgumentException()
        {
            var constraint = Constraint.Named("Ready", c => c.Is("a", 1));

            Assert.Throws<ArgumentException>(() => new ConstraintLibrary(new[] { constraint, constraint }));
        }

        /// <summary>A known name finds its constraint.</summary>
        [Test]
        public void TryGet_KnownName_ReturnsConstraint()
        {
            var constraint = Constraint.Named("Ready", c => c.Is("a", 1));
            new ConstraintLibrary(new[] { constraint }).TryGet("Ready", out var found);

            Assert.That(found, Is.SameAs(constraint));
        }

        /// <summary>Names are case-sensitive.</summary>
        [Test]
        public void TryGet_NameDifferingInCase_ReturnsFalse()
        {
            var library = new ConstraintLibrary(new[] { Constraint.Named("Ready", c => c.Is("a", 1)) });

            Assert.That(library.TryGet("ready", out _), Is.False);
        }

        /// <summary>An unknown name fails with the name in the message.</summary>
        [Test]
        public void Get_UnknownName_ThrowsKeyNotFoundException()
        {
            Assert.That(
                () => ConstraintLibrary.Empty.Get("Ready"),
                Throws.TypeOf<KeyNotFoundException>().With.Message.EqualTo("No constraint named 'Ready'"));
        }

        /// <summary>The library keeps the order given.</summary>
        [Test]
        public void Constraints_AfterConstruction_KeepGivenOrder()
        {
            var library = new ConstraintLibrary(new[]
            {
                Constraint.Named("Zeta", c => c.Is("a", 1)),
                Constraint.Named("Alpha", c => c.Is("b", 1)),
            });

            Assert.That(library.Constraints.Select(constraint => constraint.Name), Is.EqualTo(new[] { "Zeta", "Alpha" }));
        }

        /// <summary>The empty library has no constraint.</summary>
        [Test]
        public void Empty_Count_IsZero()
        {
            Assert.That(ConstraintLibrary.Empty.Count, Is.EqualTo(0));
        }
    }
}
