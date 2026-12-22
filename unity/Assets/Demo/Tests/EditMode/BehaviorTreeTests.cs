namespace HtnGraph.Demo.Tests
{
    using HtnGraph.Demo.BehaviorTree;
    using NUnit.Framework;

    /// <summary>Tests of the demo's Behavior Tree nodes.</summary>
    public class BehaviorTreeTests
    {
        /// <summary>A selector tries the next child when one fails.</summary>
        [Test]
        public void Selector_FirstChildFails_TicksSecond()
        {
            var ticked = false;
            new SelectorNode(new ConditionNode(() => false), new ConditionNode(() => ticked = true)).Tick();

            Assert.That(ticked, Is.True);
        }

        /// <summary>A sequence stops at the first failure.</summary>
        [Test]
        public void Sequence_FirstChildFails_StopsAndFails()
        {
            var ticked = false;
            var status = new SequenceNode(new ConditionNode(() => false), new ConditionNode(() => ticked = true)).Tick();

            Assert.That((status, ticked), Is.EqualTo((NodeStatus.Failure, false)));
        }

        /// <summary>A false predicate fails.</summary>
        [Test]
        public void Condition_PredicateFalse_ReturnsFailure()
        {
            Assert.That(new ConditionNode(() => false).Tick(), Is.EqualTo(NodeStatus.Failure));
        }
    }
}
