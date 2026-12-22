namespace HtnGraph.Tests.Execution
{
    using HtnGraph.Execution;
    using NUnit.Framework;

    /// <summary>Tests of the agent's stop reasons and of clearing a stop.</summary>
    public class HtnAgentStopTests
    {
        /// <summary>A satisfied goal stops the agent.</summary>
        [Test]
        public void Tick_GoalHolds_StopsWithGoalReached()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("at_goal", true);

            Assert.That(kit.Agent(Goal(), AgentTestKit.Patrol()).Tick().StopReason, Is.EqualTo(AgentStopReason.GoalReached));
        }

        /// <summary>The goal stop aborts a running action.</summary>
        [Test]
        public void Tick_GoalHoldsWhileRunning_AbortsAction()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Running);
            var agent = kit.Agent(Goal(), AgentTestKit.Patrol());
            agent.Tick();
            kit.Blackboard.Set("at_goal", true);
            agent.Tick();

            Assert.That(kit.Log, Does.Contain("OnAbort:walk"));
        }

        /// <summary>Roots that cannot be planned stop the agent with NoPlan.</summary>
        [Test]
        public void Tick_PlannerReturnsNoTask_StopsWithNoPlan()
        {
            var kit = new AgentTestKit();

            Assert.That(kit.Agent(AgentTestKit.Impossible()).Tick().StopReason, Is.EqualTo(AgentStopReason.NoPlan));
        }

        /// <summary>Roots planned to methods without subtasks give an empty plan, which is no plan.</summary>
        [Test]
        public void Tick_AllRootsEmptyMethods_StopsWithNoPlan()
        {
            var kit = new AgentTestKit();

            Assert.That(kit.Agent(AgentTestKit.Sequence("idle")).Tick().StopReason, Is.EqualTo(AgentStopReason.NoPlan));
        }

        /// <summary>Five consecutive failures stall the agent.</summary>
        [Test]
        public void Tick_FiveConsecutiveFailures_StopsWithStalled()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Failure, TaskStatus.Failure, TaskStatus.Failure, TaskStatus.Failure, TaskStatus.Failure);

            Assert.That(AgentTestKit.TickTimes(kit.Agent(AgentTestKit.Patrol()), 5).StopReason, Is.EqualTo(AgentStopReason.Stalled));
        }

        /// <summary>A success between failures resets the counter.</summary>
        [Test]
        public void Tick_FailureThenSuccess_ResetsStallCounter()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Failure, TaskStatus.Failure, TaskStatus.Success, TaskStatus.Failure, TaskStatus.Failure);
            kit.Script("look", TaskStatus.Failure);
            var agent = kit.Agent(new HtnAgentOptions(stallLimit: 3), AgentTestKit.Patrol());
            AgentTestKit.TickTimes(agent, 5);

            Assert.That(agent.IsStopped, Is.False);
        }

        /// <summary>Stopped is raised once even when the agent is ticked again.</summary>
        [Test]
        public void Tick_Stopped_RaisesStoppedOnce()
        {
            var kit = new AgentTestKit();
            AgentTestKit.TickTimes(kit.Agent(AgentTestKit.Impossible()), 3);

            Assert.That(kit.Stops, Is.EqualTo(new[] { AgentStopReason.NoPlan }));
        }

        /// <summary>A stopped agent returns its reason and executes nothing.</summary>
        [Test]
        public void Tick_AfterStop_ReturnsStopReasonWithoutExecuting()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("at_goal", true);
            var agent = kit.Agent(Goal(), AgentTestKit.Patrol());
            agent.Tick();
            var result = agent.Tick();

            Assert.That((result.StopReason, result.Task), Is.EqualTo(((AgentStopReason?)AgentStopReason.GoalReached, (HtnGraph.Domain.PrimitiveTask)null)));
        }

        /// <summary>Ticks of a stopped agent are not counted.</summary>
        [Test]
        public void Tick_AfterStop_DoesNotIncrementTickCount()
        {
            var kit = new AgentTestKit();
            var agent = kit.Agent(AgentTestKit.Impossible());
            AgentTestKit.TickTimes(agent, 3);

            Assert.That(agent.TickCount, Is.EqualTo(1));
        }

        /// <summary>Resume makes the next tick replan.</summary>
        [Test]
        public void Resume_AfterNoPlan_ReplansNextTick()
        {
            var kit = new AgentTestKit();
            var agent = kit.Agent(AgentTestKit.Impossible());
            agent.Tick();
            kit.Blackboard.Set("never", true);
            agent.Resume();

            Assert.That(agent.Tick().ReplanTrigger, Is.EqualTo(ReplanTrigger.Requested));
        }

        /// <summary>RequestReplan clears a goal stop.</summary>
        [Test]
        public void RequestReplan_AfterGoalReached_ClearsStop()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("at_goal", true);
            var agent = kit.Agent(Goal(), AgentTestKit.Patrol());
            agent.Tick();
            agent.RequestReplan();

            Assert.That(agent.IsStopped, Is.False);
        }

        private static HtnAgentOptions Goal()
        {
            return new HtnAgentOptions(AgentTestKit.Is("at_goal", true));
        }
    }
}
