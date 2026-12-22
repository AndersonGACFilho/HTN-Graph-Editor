namespace HtnGraph.Tests.Planning
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using NUnit.Framework;

    /// <summary>Tests of decomposition records.</summary>
    public class MethodDecompositionTests
    {
        private static readonly CompoundTask Task = new CompoundTask("pick", "Pick");
        private static readonly Method First = new Method("pick.first", "First", new Constraint[0], new ITask[0]);
        private static readonly Method Second = new Method("pick.second", "Second", new Constraint[0], new ITask[0]);

        /// <summary>Rebasing changes only the span and the flag.</summary>
        [Test]
        public void Rebased_NewSpan_KeepsMethodAndCandidates()
        {
            var record = Record(new[] { First });
            var expected = new MethodDecomposition(Second, Task, 0, 2, 1, new[] { First, Second }, new[] { First }, true);

            Assert.That(record.Rebased(0, 2, true), Is.EqualTo(expected));
        }

        /// <summary>Equal fields give equal records.</summary>
        [Test]
        public void Equals_SameFields_ReturnsTrue()
        {
            Assert.That(Record(new[] { First }).Equals(Record(new[] { First })), Is.True);
        }

        /// <summary>A different failed list gives different records.</summary>
        [Test]
        public void Equals_DifferentFailedList_ReturnsFalse()
        {
            Assert.That(Record(new[] { First }).Equals(Record(new Method[0])), Is.False);
        }

        /// <summary>An end before the start is rejected.</summary>
        [Test]
        public void Constructor_EndBeforeStart_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new MethodDecomposition(Second, Task, 3, 2, 0, new[] { Second }, new Method[0]));
        }

        /// <summary>A span with equal ends is empty.</summary>
        [Test]
        public void IsEmpty_StartEqualsEnd_ReturnsTrue()
        {
            Assert.That(new MethodDecomposition(Second, Task, 2, 2, 0, new[] { Second }, new Method[0]).IsEmpty, Is.True);
        }

        private static MethodDecomposition Record(Method[] failed)
        {
            return new MethodDecomposition(Second, Task, 3, 5, 1, new[] { First, Second }, failed);
        }
    }
}
