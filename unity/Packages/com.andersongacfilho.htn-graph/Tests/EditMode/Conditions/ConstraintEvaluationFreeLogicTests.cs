namespace HtnGraph.Tests.Conditions
{
    using HtnGraph.Conditions;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine.TestTools.Constraints;
    using Is = UnityEngine.TestTools.Constraints.Is;

    /// <summary>Tests of list evaluation with free logic (#59).</summary>
    public class ConstraintEvaluationFreeLogicTests
    {
        /// <summary>A failing custom constraint after a holding data one fails the list.</summary>
        [Test]
        public void AreSatisfied_DataThenFailingCustom_ReturnsFalse()
        {
            Assert.That(ConstraintEvaluation.AreSatisfied(Example(), State()), Is.False);
        }

        /// <summary>Evaluation stops at the first failure.</summary>
        [Test]
        public void AreSatisfied_FailingDataBeforeCustom_DoesNotCallCustom()
        {
            var called = false;
            var constraints = new[] { new Constraint("A", new Condition("x", ConditionOperator.Equal, 2)), Constraint.Custom("C", s => called = true) };
            ConstraintEvaluation.AreSatisfied(constraints, State());

            Assert.That(called, Is.False);
        }

        /// <summary>Rule 8: free logic adds no key.</summary>
        [Test]
        public void FindUnsatisfiedKeys_OnlyCustomFails_ReturnsEmpty()
        {
            Assert.That(ConstraintEvaluation.FindUnsatisfiedKeys(Example(), State()), Is.Empty);
        }

        /// <summary>Rule 8: one entry for the custom constraint.</summary>
        [Test]
        public void FindUnsatisfied_OnlyCustomFails_ReturnsOneEntry()
        {
            Assert.That(ConstraintEvaluation.FindUnsatisfied(Example(), State()).Count, Is.EqualTo(1));
        }

        /// <summary>A non-allocating lambda allocates nothing through the plugin.</summary>
        [Test]
        public void AreSatisfied_NonAllocatingCustom_DoesNotAllocate()
        {
            var constraints = new[] { new Constraint("A", new Condition("x", ConditionOperator.Equal, 1)), Constraint.Custom("C", s => s.ContainsKey("x")) };
            var state = State();
            ConstraintEvaluation.AreSatisfied(constraints, state);

            Assert.That(() => { ConstraintEvaluation.AreSatisfied(constraints, state); }, Is.Not.AllocatingGCMemory());
        }

        private static Constraint[] Example()
        {
            return new[] { new Constraint("A", new Condition("x", ConditionOperator.Equal, 1)), Constraint.Custom("Has A or B", s => false) };
        }

        private static WorldState State()
        {
            var state = new WorldState();
            state.Set("x", 1);
            return state;
        }
    }
}
