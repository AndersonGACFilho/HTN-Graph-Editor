namespace HtnGraph.Tests.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using NUnit.Framework;

    /// <summary>Tests of the planning queue: deferral, budgets, order, adoption and isolation.</summary>
    public class PlanningQueueTests
    {
        /// <summary>A tick that needs a plan waits for the queue.</summary>
        [Test]
        public void Tick_ReplanNeeded_ReturnsWaitingForPlanning()
        {
            var queue = new PlanningQueue();

            Assert.That(Agent(new AgentTestKit(), queue).Tick().WaitingForPlanning, Is.True);
        }

        /// <summary>Enqueuing aborts the running action.</summary>
        [Test]
        public void Tick_ReplanNeeded_AbortsRunningAction()
        {
            var queue = new PlanningQueue();
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Running);
            var agent = Agent(kit, queue);
            agent.Tick();
            queue.ProcessFrame();
            agent.Tick();
            agent.RequestReplan();
            agent.Tick();

            Assert.That(kit.Log, Does.Contain("OnAbort:walk"));
        }

        /// <summary>An agent is queued once however many ticks it waits.</summary>
        [Test]
        public void Tick_ReplanNeeded_EnqueuesOnce()
        {
            var queue = new PlanningQueue();
            var agent = Agent(new AgentTestKit(), queue);
            agent.Tick();
            agent.Tick();

            Assert.That(queue.PendingCount, Is.EqualTo(1));
        }

        /// <summary>One waiting agent gets one plan.</summary>
        [Test]
        public void ProcessFrame_OneAgent_BuildsOnePlan()
        {
            var queue = new PlanningQueue();
            Agent(new AgentTestKit(), queue).Tick();

            Assert.That(queue.ProcessFrame(), Is.EqualTo(1));
        }

        /// <summary>Six agents with a budget of four leave two waiting.</summary>
        [Test]
        public void ProcessFrame_SixAgentsBudgetFour_DefersTwo()
        {
            var queue = new PlanningQueue(4);
            TickAll(Agents(6, queue));
            queue.ProcessFrame();

            Assert.That(queue.PendingCount, Is.EqualTo(2));
        }

        /// <summary>Reaching the time budget leaves the rest waiting.</summary>
        [Test]
        public void ProcessFrame_TimeBudgetExceeded_DefersRest()
        {
            var queue = new PlanningQueue(10, 15, SteppingClock(10));
            TickAll(Agents(4, queue));
            queue.ProcessFrame();

            Assert.That(queue.PendingCount, Is.EqualTo(2));
        }

        /// <summary>A first plan slower than the budget is still built.</summary>
        [Test]
        public void ProcessFrame_SlowFirstPlan_StillBuildsOne()
        {
            var queue = new PlanningQueue(10, 1, SteppingClock(100));
            TickAll(Agents(3, queue));

            Assert.That(queue.ProcessFrame(), Is.EqualTo(1));
        }

        /// <summary>Agents are served in the order they enqueued.</summary>
        [Test]
        public void ProcessFrame_ServesFirstInFirstOut()
        {
            var queue = new PlanningQueue(1);
            var agents = Agents(3, queue);
            agents[1].Tick();
            agents[0].Tick();
            agents[2].Tick();
            queue.ProcessFrame();

            Assert.That(agents.Select(queue.IsQueued), Is.EqualTo(new[] { true, false, true }));
        }

        /// <summary>An agent that stopped while waiting is skipped and does not use the budget.</summary>
        [Test]
        public void ProcessFrame_StoppedAgent_IsSkippedWithoutCounting()
        {
            var queue = new PlanningQueue(1);
            var stoppingKit = new AgentTestKit();
            var stopping = stoppingKit.Agent(new HtnAgentOptions(AgentTestKit.Is("at_goal", true), planningQueue: queue), AgentTestKit.Patrol());
            var waiting = Agent(new AgentTestKit(), queue);
            stopping.Tick();
            waiting.Tick();
            stoppingKit.Blackboard.Set("at_goal", true);
            stopping.Tick();
            queue.ProcessFrame();

            Assert.That(queue.IsQueued(waiting), Is.False);
        }

        /// <summary>The tick after the frame adopts the plan and executes its first task.</summary>
        [Test]
        public void Tick_AfterProcessFrame_AdoptsPlanAndExecutes()
        {
            var queue = new PlanningQueue();
            var agent = Agent(new AgentTestKit(), queue);
            agent.Tick();
            queue.ProcessFrame();

            Assert.That(agent.Tick().Task.Id, Is.EqualTo("walk"));
        }

        /// <summary>Adoption raises PlanChanged with the trigger stored at enqueue.</summary>
        [Test]
        public void Tick_AfterProcessFrame_RaisesPlanChangedWithStoredTrigger()
        {
            var queue = new PlanningQueue();
            var kit = new AgentTestKit();
            var agent = Agent(kit, queue);
            agent.Tick();
            queue.ProcessFrame();
            agent.Tick();

            Assert.That(kit.Changes.Single().Trigger, Is.EqualTo(ReplanTrigger.NoPlan));
        }

        /// <summary>A blackboard change after planning validates the stored plan before adoption.</summary>
        [Test]
        public void Tick_BlackboardChangedSincePlanning_ValidatesStoredPlan()
        {
            var queue = new PlanningQueue();
            var kit = new AgentTestKit();
            var agent = Agent(kit, queue);
            agent.Tick();
            queue.ProcessFrame();
            kit.Blackboard.Set("noise", 1);
            agent.Tick();

            Assert.That(kit.Validations, Is.EqualTo(1));
        }

        /// <summary>An invalid stored plan sends the agent to the back of the queue.</summary>
        [Test]
        public void Tick_StoredPlanInvalid_ReenqueuesAtBack()
        {
            var queue = new PlanningQueue(1);
            var kit = new AgentTestKit();
            kit.Blackboard.Set("door_locked", false);
            var entering = kit.Agent(new HtnAgentOptions(planningQueue: queue), AgentTestKit.Enter());
            var other = Agent(new AgentTestKit(), queue);
            entering.Tick();
            other.Tick();
            queue.ProcessFrame();
            kit.Blackboard.Set("door_locked", true);
            entering.Tick();
            queue.ProcessFrame();

            Assert.That((queue.IsQueued(entering), queue.IsQueued(other)), Is.EqualTo((true, false)));
        }

        /// <summary>New roots discard a stored plan; the next tick waits again.</summary>
        [Test]
        public void SetRootTasks_WithStoredPlan_DiscardsIt()
        {
            var queue = new PlanningQueue();
            var agent = Agent(new AgentTestKit(), queue);
            agent.Tick();
            queue.ProcessFrame();
            agent.SetRootTasks(agent.RootTasks.ToArray());

            Assert.That(agent.Tick().WaitingForPlanning, Is.True);
        }

        /// <summary>Reaching the goal while waiting leaves the queue.</summary>
        [Test]
        public void Tick_GoalReachedWhileQueued_LeavesQueue()
        {
            var queue = new PlanningQueue();
            var kit = new AgentTestKit();
            var agent = kit.Agent(new HtnAgentOptions(AgentTestKit.Is("at_goal", true), planningQueue: queue), AgentTestKit.Patrol());
            agent.Tick();
            kit.Blackboard.Set("at_goal", true);
            agent.Tick();

            Assert.That(queue.IsQueued(agent), Is.False);
        }

        /// <summary>Disposing a waiting agent leaves the queue.</summary>
        [Test]
        public void Dispose_QueuedAgent_LeavesQueue()
        {
            var queue = new PlanningQueue();
            var agent = Agent(new AgentTestKit(), queue);
            agent.Tick();
            agent.Dispose();

            Assert.That(queue.PendingCount, Is.EqualTo(0));
        }

        /// <summary>Rule 16: thirty alarmed agents with a budget of four are served in eight frames.</summary>
        [Test]
        public void ProcessFrame_ThirtyAgentsBudgetFour_TakesEightFrames()
        {
            var queue = new PlanningQueue(4);
            var channel = new SharedFactChannel();
            var agents = Enumerable.Range(0, 30).Select(_ => Watcher(queue, channel)).ToList();
            TickAll(agents);
            while (queue.PendingCount > 0)
            {
                queue.ProcessFrame();
            }

            TickAll(agents);
            channel.Raise("alarm_raised", true);
            TickAll(agents);
            var deferred = new List<int>();
            queue.FrameProcessed.Subscribe(frame => deferred.Add(frame.Deferred));
            while (queue.PendingCount > 0)
            {
                queue.ProcessFrame();
            }

            Assert.That(deferred, Is.EqualTo(new[] { 26, 22, 18, 14, 10, 6, 2, 0 }));
        }

        /// <summary>FrameProcessed reports the agents still waiting.</summary>
        [Test]
        public void ProcessFrame_RaisesFrameProcessedWithDeferredCount()
        {
            var queue = new PlanningQueue(4);
            PlanningQueueFrame frame = null;
            queue.FrameProcessed.Subscribe(f => frame = f);
            TickAll(Agents(6, queue));
            queue.ProcessFrame();

            Assert.That(frame.Deferred, Is.EqualTo(2));
        }

        /// <summary>A budget of zero plans is rejected.</summary>
        [Test]
        public void Constructor_ZeroPlansPerFrame_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlanningQueue(0));
        }

        /// <summary>Two queues (two worlds) do not affect each other.</summary>
        [Test]
        public void ProcessFrame_TwoQueues_AreIndependent()
        {
            var first = new PlanningQueue();
            var second = new PlanningQueue();
            Agent(new AgentTestKit(), first).Tick();
            Agent(new AgentTestKit(), second).Tick();
            first.ProcessFrame();

            Assert.That(second.PendingCount, Is.EqualTo(1));
        }

        private static HtnAgent Agent(AgentTestKit kit, PlanningQueue queue)
        {
            return kit.Agent(new HtnAgentOptions(planningQueue: queue), AgentTestKit.Patrol());
        }

        private static List<HtnAgent> Agents(int count, PlanningQueue queue)
        {
            return Enumerable.Range(0, count).Select(_ => Agent(new AgentTestKit(), queue)).ToList();
        }

        private static void TickAll(IEnumerable<HtnAgent> agents)
        {
            foreach (var agent in agents)
            {
                agent.Tick();
            }
        }

        private static HtnAgent Watcher(PlanningQueue queue, SharedFactChannel channel)
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("alarm_raised", false);
            kit.Script("idle", Enumerable.Repeat(TaskStatus.Running, 10).ToArray());
            var calm = AgentTestKit.Is("alarm_raised", false);
            var watch = new CompoundTask("watch", "Watch");
            watch.AddMethod(AgentTestKit.Method("watch.calm", calm, calm, AgentTestKit.Primitive("idle")));
            watch.AddMethod(AgentTestKit.Method("watch.alert", AgentTestKit.Is("alarm_raised", true), null, AgentTestKit.Primitive("run")));
            var agent = kit.Agent(new HtnAgentOptions(planningQueue: queue), watch);
            agent.ListenTo(channel);
            return agent;
        }

        private static Func<TimeSpan> SteppingClock(double millisecondsPerCall)
        {
            var calls = 0;
            return () => TimeSpan.FromMilliseconds(millisecondsPerCall * calls++);
        }
    }
}
