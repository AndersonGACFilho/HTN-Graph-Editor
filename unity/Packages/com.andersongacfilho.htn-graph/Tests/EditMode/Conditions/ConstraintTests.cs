namespace HtnGraph.Tests.Conditions
{
    using System;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine.TestTools.Constraints;
    using Is = UnityEngine.TestTools.Constraints.Is;

    /// <summary>Tests of named constraints: evaluation, reports, the builder form and equality.</summary>
    public class ConstraintTests
    {
        /// <summary>A blank name is rejected.</summary>
        [Test]
        public void Constructor_BlankName_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new Constraint("   "));
        }

        /// <summary>The name is trimmed.</summary>
        [Test]
        public void Constructor_NameWithSpaces_IsTrimmed()
        {
            Assert.That(new Constraint("  Has A  ").Name, Is.EqualTo("Has A"));
        }

        /// <summary>A null condition is rejected.</summary>
        [Test]
        public void Constructor_NullCondition_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new Constraint("c", new Condition[] { null }));
        }

        /// <summary>A constraint without conditions always holds.</summary>
        [Test]
        public void IsSatisfied_NoConditions_ReturnsTrue()
        {
            Assert.That(new Constraint("Always").IsSatisfied(new WorldState()), Is.True);
        }

        /// <summary>All conditions holding satisfy the constraint.</summary>
        [Test]
        public void IsSatisfied_AllHold_ReturnsTrue()
        {
            var state = State(("HasA", true), ("HasB", true));

            Assert.That(HasAAndB().IsSatisfied(state), Is.True);
        }

        /// <summary>One failing condition fails the constraint.</summary>
        [Test]
        public void IsSatisfied_OneFails_ReturnsFalse()
        {
            var state = State(("HasA", true), ("HasB", false));

            Assert.That(HasAAndB().IsSatisfied(state), Is.False);
        }

        /// <summary>Evaluation stops at the first failure, so a later type error is not raised.</summary>
        [Test]
        public void IsSatisfied_FirstFailsSecondWouldThrow_ReturnsFalse()
        {
            var constraint = Constraint.Named("c", c => c.Is("Missing", true).Greater("Flag", 0));

            Assert.That(constraint.IsSatisfied(State(("Flag", true))), Is.False);
        }

        /// <summary>A range on one key evaluates both bounds: 20 &lt; Health &lt; 50 with 60 fails.</summary>
        [Test]
        public void IsSatisfied_RangeOnSameKey_EvaluatesBoth()
        {
            var constraint = Constraint.Named("Hurt", c => c.Greater("Health", 20).Less("Health", 50));

            Assert.That(constraint.IsSatisfied(State(("Health", 60))), Is.False);
        }

        /// <summary>Every failing condition is reported, in order.</summary>
        [Test]
        public void FindUnsatisfied_TwoFail_ReturnsBothInOrder()
        {
            var keys = HasAAndB().FindUnsatisfied(State(("HasA", false))).Select(entry => entry.Condition.Key);

            Assert.That(keys, Is.EqualTo(new[] { "HasA", "HasB" }));
        }

        /// <summary>A missing key is reported as missing.</summary>
        [Test]
        public void FindUnsatisfied_MissingKey_ReportsKeyMissing()
        {
            var report = HasAAndB().FindUnsatisfied(State(("HasA", true))).Single();

            Assert.That(report.IsKeyMissing, Is.True);
        }

        /// <summary>A present key reports the value the state held.</summary>
        [Test]
        public void FindUnsatisfied_PresentKey_ReportsActualValue()
        {
            var report = HasAAndB().FindUnsatisfied(State(("HasA", true), ("HasB", false))).Single();

            Assert.That(report.Actual, Is.EqualTo(WorldValue.FromBool(false)));
        }

        /// <summary>The report evaluates every condition, so a later type error is raised.</summary>
        [Test]
        public void FindUnsatisfied_LaterConditionTypeError_Throws()
        {
            var constraint = Constraint.Named("c", c => c.Is("Missing", true).Greater("Flag", 0));

            Assert.Throws<WorldValueException>(() => constraint.FindUnsatisfied(State(("Flag", true))));
        }

        /// <summary>Nothing is reported when everything holds.</summary>
        [Test]
        public void FindUnsatisfied_AllHold_ReturnsEmpty()
        {
            Assert.That(HasAAndB().FindUnsatisfied(State(("HasA", true), ("HasB", true))), Is.Empty);
        }

        /// <summary>The builder form keeps the order of its calls.</summary>
        [Test]
        public void Named_TwoBuilderCalls_CreatesConditionsInOrder()
        {
            var constraint = Constraint.Named("Can Shoot", c => c.Greater("Ammo", 0).IsNot("Reloading", true));
            var expected = new[]
            {
                new Condition("Ammo", ConditionOperator.Greater, 0),
                new Condition("Reloading", ConditionOperator.NotEqual, true),
            };

            Assert.That(constraint.Conditions, Is.EqualTo(expected));
        }

        /// <summary>A null definition is rejected.</summary>
        [Test]
        public void Named_NullDefine_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => Constraint.Named("c", null));
        }

        /// <summary>Same name and conditions are equal.</summary>
        [Test]
        public void Equals_SameNameSameConditions_IsTrue()
        {
            Assert.That(HasAAndB().Equals(HasAAndB()), Is.True);
        }

        /// <summary>Order matters for equality.</summary>
        [Test]
        public void Equals_SameNameDifferentOrder_IsFalse()
        {
            var reversed = Constraint.Named("Has A and B", c => c.Is("HasB", true).Is("HasA", true));

            Assert.That(HasAAndB().Equals(reversed), Is.False);
        }

        /// <summary>Evaluating a satisfied constraint allocates nothing.</summary>
        [Test]
        public void IsSatisfied_SatisfiedConstraint_DoesNotAllocate()
        {
            var constraint = HasAAndB();
            var state = State(("HasA", true), ("HasB", true));
            constraint.IsSatisfied(state);

            Assert.That(() => { constraint.IsSatisfied(state); }, Is.Not.AllocatingGCMemory());
        }

        private static Constraint HasAAndB()
        {
            return Constraint.Named("Has A and B", c => c.Is("HasA", true).Is("HasB", true));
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
