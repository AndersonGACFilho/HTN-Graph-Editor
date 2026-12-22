namespace HtnGraph.Tests.Execution
{
    using System;
    using HtnGraph.Execution;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the delegate-backed action.</summary>
    public class DelegateActionTests
    {
        /// <summary>Tick returns the tick delegate's status.</summary>
        [Test]
        public void Tick_CallsTickDelegate()
        {
            var action = new DelegateAction(context => TaskStatus.Failure);

            Assert.That(action.Tick(Context()), Is.EqualTo(TaskStatus.Failure));
        }

        /// <summary>A missing abort hook does nothing.</summary>
        [Test]
        public void OnAbort_NullDelegate_DoesNothing()
        {
            var action = new DelegateAction(context => TaskStatus.Running);

            Assert.DoesNotThrow(() => action.OnAbort(Context()));
        }

        private static AgentContext Context()
        {
            return new AgentContext("agent", new WorldState(), new Random(1));
        }
    }
}
