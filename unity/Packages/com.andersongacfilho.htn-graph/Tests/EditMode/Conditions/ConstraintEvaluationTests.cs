namespace HtnGraph.Tests.Conditions
{
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine.TestTools.Constraints;
    using Is = UnityEngine.TestTools.Constraints.Is;

    /// <summary>Tests of evaluating ordered constraint lists and the spec's key report.</summary>
    public class ConstraintEvaluationTests
    {
        /// <summary>An empty list holds.</summary>
        [Test]
        public void AreSatisfied_EmptyList_ReturnsTrue()
        {
            Assert.That(ConstraintEvaluation.AreSatisfied(new Constraint[0], new WorldState()), Is.True);
        }

        /// <summary>A failing second constraint fails the list.</summary>
        [Test]
        public void AreSatisfied_SecondConstraintFails_ReturnsFalse()
        {
            var constraints = new[]
            {
                Constraint.Named("A", c => c.Is("a", 1)),
                Constraint.Named("B", c => c.Is("b", 2)),
            };

            Assert.That(ConstraintEvaluation.AreSatisfied(constraints, State(("a", 1), ("b", 3))), Is.False);
        }

        /// <summary>The report follows the order of the constraints.</summary>
        [Test]
        public void FindUnsatisfied_TwoConstraints_KeepsConstraintOrder()
        {
            var constraints = new[]
            {
                Constraint.Named("First", c => c.Is("a", 1)),
                Constraint.Named("Second", c => c.Is("b", 2)),
            };

            var names = ConstraintEvaluation.FindUnsatisfied(constraints, new WorldState())
                .Select(entry => entry.Constraint.Name);

            Assert.That(names, Is.EqualTo(new[] { "First", "Second" }));
        }

        /// <summary>Rule 12, first example: [A: {x = 1, y = 2}, B: {x = 3}] with {y: 2} gives ["x"].</summary>
        [Test]
        public void FindUnsatisfiedKeys_MissingKey_ReturnsKey()
        {
            var keys = ConstraintEvaluation.FindUnsatisfiedKeys(RuleTwelveConstraints(), State(("y", 2)));

            Assert.That(keys, Is.EqualTo(new[] { "x" }));
        }

        /// <summary>Rule 12, second example: with {x: 5, y: 0} gives ["x", "y"].</summary>
        [Test]
        public void FindUnsatisfiedKeys_DuplicateKeyAcrossConstraints_ReturnsItOnce()
        {
            var keys = ConstraintEvaluation.FindUnsatisfiedKeys(RuleTwelveConstraints(), State(("x", 5), ("y", 0)));

            Assert.That(keys, Is.EqualTo(new[] { "x", "y" }));
        }

        /// <summary>Evaluating a satisfied list allocates nothing.</summary>
        [Test]
        public void AreSatisfied_SatisfiedList_DoesNotAllocate()
        {
            var constraints = new[]
            {
                Constraint.Named("A", c => c.Is("a", 1)),
                Constraint.Named("B", c => c.Greater("b", 0)),
            };
            var state = State(("a", 1), ("b", 2));
            ConstraintEvaluation.AreSatisfied(constraints, state);

            Assert.That(() => { ConstraintEvaluation.AreSatisfied(constraints, state); }, Is.Not.AllocatingGCMemory());
        }

        private static Constraint[] RuleTwelveConstraints()
        {
            return new[]
            {
                Constraint.Named("A", c => c.Is("x", 1).Is("y", 2)),
                Constraint.Named("B", c => c.Is("x", 3)),
            };
        }

        private static WorldState State(params (string Key, WorldValue Value)[] entries)
        {
            var state = new WorldState();
            foreach (var (key, value) in entries)
            {
                state.Set(key, value);
            }

            return state;
        }
    }
}
