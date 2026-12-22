namespace HtnGraph.Tests.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of root changes, requested replans, plan change events, construction checks and disposal.</summary>
    public class HtnAgentControlTests
    {
        /// <summary>New roots are planned on the next tick.</summary>
        [Test]
        public void SetRootTasks_NextTick_PlansNewRoots()
        {
            var kit = new AgentTestKit();
            var guard = AgentTestKit.Sequence("guard", AgentTestKit.Primitive("stand"));
            var agent = kit.Agent(AgentTestKit.Patrol(), guard);
            agent.Tick();
            agent.SetRootTasks(new ITask[] { guard });

            Assert.That(agent.Tick().Task.Id, Is.EqualTo("stand"));
        }

        /// <summary>The running action is aborted on the next tick, not immediately.</summary>
        [Test]
        public void SetRootTasks_WhileRunning_AbortsOnNextTick()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Running);
            var guard = AgentTestKit.Sequence("guard", AgentTestKit.Primitive("stand"));
            var agent = kit.Agent(AgentTestKit.Patrol(), guard);
            agent.Tick();
            agent.SetRootTasks(new ITask[] { guard });
            var abortedBeforeTick = kit.Log.Contains("OnAbort:walk");
            agent.Tick();

            Assert.That((abortedBeforeTick, kit.Log.Contains("OnAbort:walk")), Is.EqualTo((false, true)));
        }

        /// <summary>The trigger is RootTasksChanged.</summary>
        [Test]
        public void SetRootTasks_TriggerIsRootTasksChanged()
        {
            var kit = new AgentTestKit();
            var agent = kit.Agent(AgentTestKit.Patrol());
            agent.Tick();
            agent.SetRootTasks(new ITask[] { agent.RootTasks[0] });

            Assert.That(agent.Tick().ReplanTrigger, Is.EqualTo(ReplanTrigger.RootTasksChanged));
        }

        /// <summary>The agent keeps its own copy of the roots.</summary>
        [Test]
        public void SetRootTasks_CallerMutatesList_RootsUnchanged()
        {
            var kit = new AgentTestKit();
            var patrol = AgentTestKit.Patrol();
            var agent = kit.Agent(patrol);
            var roots = new List<ITask> { patrol };
            agent.SetRootTasks(roots);
            roots.Clear();

            Assert.That(agent.RootTasks, Is.EqualTo(new ITask[] { patrol }));
        }

        /// <summary>The trigger of RequestReplan is Requested.</summary>
        [Test]
        public void RequestReplan_TriggerIsRequested()
        {
            var kit = new AgentTestKit();
            var agent = kit.Agent(AgentTestKit.Patrol());
            agent.Tick();
            agent.RequestReplan();

            Assert.That(agent.Tick().ReplanTrigger, Is.EqualTo(ReplanTrigger.Requested));
        }

        /// <summary>A violation's plan change carries the cut plan with the cursor on the running task.</summary>
        [Test]
        public void PlanChanged_Violation_CarriesCutPlanCursor()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("route_is_dangerous", true);
            kit.Script("take_detour", TaskStatus.Running);
            var agent = kit.Agent(AgentTestKit.ReachExit());
            agent.Tick();
            kit.Blackboard.Set("route_is_dangerous", false);
            agent.Tick();
            var previous = kit.Changes.Last().PreviousPlan;

            Assert.That((previous.Current.Id, previous.CurrentStarted), Is.EqualTo(("take_detour", true)));
        }

        /// <summary>After a failure, the plan change carries the failed plan with its cursor at the failed task.</summary>
        [Test]
        public void PlanChanged_ActionFailed_PreviousPlanCursorAtFailedTask()
        {
            var kit = new AgentTestKit();
            kit.Script("look", TaskStatus.Failure);
            AgentTestKit.TickTimes(kit.Agent(AgentTestKit.Patrol()), 3);

            Assert.That(kit.Changes.Last().PreviousPlan.Current.Id, Is.EqualTo("look"));
        }

        /// <summary>When planning fails, the new plan is empty.</summary>
        [Test]
        public void PlanChanged_NoPlan_NewPlanIsEmpty()
        {
            var kit = new AgentTestKit();
            kit.Agent(AgentTestKit.Impossible()).Tick();

            Assert.That(kit.Changes.Single().NewPlan.Tasks, Is.Empty);
        }

        /// <summary>A reachable primitive whose action is not registered is rejected.</summary>
        [Test]
        public void Constructor_UnregisteredAction_ThrowsInvalidOperationException()
        {
            var patrol = AgentTestKit.Patrol();
            var registry = new ActionRegistry();
            registry.RegisterDelegate("test.walk", context => TaskStatus.Success);

            Assert.That(
                () => new HtnAgent(Planner(patrol), registry, Context(), new ITask[] { patrol }),
                Throws.InvalidOperationException.With.Message.EqualTo(
                    "Primitive tasks [look] have no action or use action ids that are not registered: [test.look]."));
        }

        /// <summary>A planner already owned by an agent is rejected.</summary>
        [Test]
        public void Constructor_SharedPlanner_ThrowsInvalidOperationException()
        {
            var kit = new AgentTestKit();
            var agent = kit.Agent(AgentTestKit.Patrol());

            Assert.That(
                () => new HtnAgent(agent.Planner, kit.Registry, Context(), agent.RootTasks),
                Throws.InvalidOperationException.With.Message.EqualTo("Planner is already owned by agent 'guard'."));
        }

        /// <summary>Disposing aborts the running action.</summary>
        [Test]
        public void Dispose_WhileRunning_CallsOnAbort()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Running);
            var agent = kit.Agent(AgentTestKit.Patrol());
            agent.Tick();
            agent.Dispose();

            Assert.That(kit.Log, Does.Contain("OnAbort:walk"));
        }

        /// <summary>A disposed agent cannot tick.</summary>
        [Test]
        public void Tick_AfterDispose_ThrowsObjectDisposedException()
        {
            var agent = new AgentTestKit().Agent(AgentTestKit.Patrol());
            agent.Dispose();

            Assert.Throws<ObjectDisposedException>(() => agent.Tick());
        }

        /// <summary>An exception thrown by an action leaves Tick.</summary>
        [Test]
        public void Tick_ActionThrows_PropagatesException()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", (TaskStatus)(-1));
            var agent = kit.Agent(AgentTestKit.Patrol());

            Assert.That(() => agent.Tick(), Throws.InvalidOperationException.With.Message.EqualTo("scripted failure"));
        }

        private static Planner Planner(CompoundTask root)
        {
            return new Planner(new HtnGraph.Domain.Domain("test", "Test", new[] { root }), new DepthFirstStrategy());
        }

        private static AgentContext Context()
        {
            return new AgentContext("other", new WorldState(), new Random(1));
        }
    }
}
