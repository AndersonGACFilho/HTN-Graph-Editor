namespace HtnGraph.Tests.Execution
{
    using System.Linq;
    using HtnGraph.Effects;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the agent tick: planning, execution, validation and replanning.</summary>
    public class HtnAgentTickTests
    {
        /// <summary>The first tick builds a plan.</summary>
        [Test]
        public void Tick_FirstTick_Replans()
        {
            var kit = new AgentTestKit();

            Assert.That(kit.Agent(AgentTestKit.Patrol()).Tick().Replanned, Is.True);
        }

        /// <summary>The first tick's trigger is NoPlan.</summary>
        [Test]
        public void Tick_FirstTick_TriggerIsNoPlan()
        {
            var kit = new AgentTestKit();

            Assert.That(kit.Agent(AgentTestKit.Patrol()).Tick().ReplanTrigger, Is.EqualTo(ReplanTrigger.NoPlan));
        }

        /// <summary>The first tick executes the first primitive.</summary>
        [Test]
        public void Tick_FirstTick_ExecutesFirstPrimitive()
        {
            var kit = new AgentTestKit();

            Assert.That(kit.Agent(AgentTestKit.Patrol()).Tick().Task.Id, Is.EqualTo("walk"));
        }

        /// <summary>A Running action is ticked again on the next tick.</summary>
        [Test]
        public void Tick_Running_KeepsSameTaskNextTick()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Running);
            var agent = kit.Agent(AgentTestKit.Patrol());
            agent.Tick();

            Assert.That(agent.Tick().Task.Id, Is.EqualTo("walk"));
        }

        /// <summary>OnStart runs once across Running ticks.</summary>
        [Test]
        public void Tick_Running_CallsOnStartOnce()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Running, TaskStatus.Running);
            AgentTestKit.TickTimes(kit.Agent(AgentTestKit.Patrol()), 2);

            Assert.That(kit.Log.Count(call => call == "OnStart:walk"), Is.EqualTo(1));
        }

        /// <summary>Success moves the cursor to the next task.</summary>
        [Test]
        public void Tick_Success_AdvancesCursor()
        {
            var kit = new AgentTestKit();

            Assert.That(kit.Agent(AgentTestKit.Patrol()).Tick().RemainingPlan.Select(t => t.Id), Is.EqualTo(new[] { "look" }));
        }

        /// <summary>A PlanAndExecute effect writes the blackboard on success.</summary>
        [Test]
        public void Tick_SuccessWithPlanAndExecuteEffect_WritesBlackboard()
        {
            var kit = new AgentTestKit();
            var pick = AgentTestKit.Primitive("pick", effects: AgentTestKit.Set("has_key", true, EffectType.PlanAndExecute));
            kit.Agent(AgentTestKit.Sequence("fetch", pick)).Tick();

            Assert.That(kit.Blackboard.ContainsKey("has_key"), Is.True);
        }

        /// <summary>A PlanOnly effect never touches the blackboard.</summary>
        [Test]
        public void Tick_SuccessWithPlanOnlyEffect_LeavesBlackboard()
        {
            var kit = new AgentTestKit();
            var pick = AgentTestKit.Primitive("pick", effects: AgentTestKit.Set("has_key", true, EffectType.PlanOnly));
            kit.Agent(AgentTestKit.Sequence("fetch", pick)).Tick();

            Assert.That(kit.Blackboard.ContainsKey("has_key"), Is.False);
        }

        /// <summary>A Failure empties the remaining plan.</summary>
        [Test]
        public void Tick_Failure_EmptiesRemainingPlan()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Failure);

            Assert.That(kit.Agent(AgentTestKit.Patrol()).Tick().RemainingPlan, Is.Empty);
        }

        /// <summary>The tick after a Failure replans with ActionFailed.</summary>
        [Test]
        public void Tick_AfterFailure_ReplansWithActionFailedTrigger()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Failure);
            var agent = kit.Agent(AgentTestKit.Patrol());
            agent.Tick();

            Assert.That(agent.Tick().ReplanTrigger, Is.EqualTo(ReplanTrigger.ActionFailed));
        }

        /// <summary>A finished plan is rebuilt from the roots.</summary>
        [Test]
        public void Tick_PlanCompleted_ReplansFromRoots()
        {
            var kit = new AgentTestKit();

            Assert.That(AgentTestKit.TickTimes(kit.Agent(AgentTestKit.Patrol()), 3).ReplanTrigger, Is.EqualTo(ReplanTrigger.PlanCompleted));
        }

        /// <summary>Without a change or an ended action nothing is validated.</summary>
        [Test]
        public void Tick_NoBlackboardChange_DoesNotValidate()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Running, TaskStatus.Running);
            AgentTestKit.TickTimes(kit.Agent(AgentTestKit.Patrol()), 3);

            Assert.That(kit.Validations, Is.EqualTo(0));
        }

        /// <summary>A blackboard write makes the next tick validate.</summary>
        [Test]
        public void Tick_BlackboardChanged_Validates()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Running, TaskStatus.Running);
            var agent = kit.Agent(AgentTestKit.Patrol());
            agent.Tick();
            kit.Blackboard.Set("noise", 1);
            agent.Tick();

            Assert.That(kit.Validations, Is.EqualTo(1));
        }

        /// <summary>An action that ended in the previous tick makes the next tick validate.</summary>
        [Test]
        public void Tick_ActionEndedPreviousTick_Validates()
        {
            var kit = new AgentTestKit();
            var agent = kit.Agent(AgentTestKit.Patrol());
            agent.Tick();
            agent.Tick();

            Assert.That(kit.Validations, Is.EqualTo(1));
        }

        /// <summary>With ValidateOnlyWhenChanged false, every tick with a plan validates.</summary>
        [Test]
        public void Tick_ValidateEveryTickOption_ValidatesWithoutChange()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Running, TaskStatus.Running, TaskStatus.Running);
            AgentTestKit.TickTimes(kit.Agent(new HtnAgentOptions(validateOnlyWhenChanged: false), AgentTestKit.Patrol()), 3);

            Assert.That(kit.Validations, Is.EqualTo(2));
        }

        /// <summary>A failing primitive precondition replans in the same tick and reports the violation.</summary>
        [Test]
        public void Tick_InfeasibleTask_ReplansSameTick()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("door_locked", false);
            kit.Script("walk", TaskStatus.Running);
            var agent = kit.Agent(AgentTestKit.Enter());
            agent.Tick();
            kit.Blackboard.Set("door_locked", true);
            var result = agent.Tick();

            Assert.That(
                (result.ReplanTrigger, result.Violation?.Kind),
                Is.EqualTo(((ReplanTrigger?)ReplanTrigger.InfeasibleTask, (PlanViolationKind?)PlanViolationKind.InfeasibleTask)));
        }

        /// <summary>Conformance case 3: the unjustified safe route is replaced by the direct walk in the same tick.</summary>
        [Test]
        public void Tick_UnjustifiedMethod_ReplansSameTick()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("route_is_dangerous", true);
            kit.Script("take_detour", TaskStatus.Running);
            var agent = kit.Agent(AgentTestKit.ReachExit());
            agent.Tick();
            kit.Blackboard.Set("route_is_dangerous", false);
            var result = agent.Tick();

            Assert.That(
                (result.ReplanTrigger, result.Task.Id),
                Is.EqualTo(((ReplanTrigger?)ReplanTrigger.UnjustifiedMethod, "walk_direct")));
        }

        /// <summary>A violation while an action runs aborts it before replanning.</summary>
        [Test]
        public void Tick_ViolationWhileRunning_CallsOnAbort()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("route_is_dangerous", true);
            kit.Script("take_detour", TaskStatus.Running);
            var agent = kit.Agent(AgentTestKit.ReachExit());
            agent.Tick();
            kit.Blackboard.Set("route_is_dangerous", false);
            agent.Tick();

            Assert.That(kit.Log, Is.EqualTo(new[] { "OnStart:take_detour", "Tick:take_detour", "OnAbort:take_detour", "OnStart:walk_direct", "Tick:walk_direct", "OnEnd:walk_direct:Success" }));
        }

        /// <summary>The aborted primitive is reported.</summary>
        [Test]
        public void Tick_ViolationWhileRunning_ReportsAbortedTask()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("route_is_dangerous", true);
            kit.Script("take_detour", TaskStatus.Running);
            var agent = kit.Agent(AgentTestKit.ReachExit());
            agent.Tick();
            kit.Blackboard.Set("route_is_dangerous", false);

            Assert.That(agent.Tick().AbortedTask.Id, Is.EqualTo("take_detour"));
        }

        /// <summary>A violation on a task not yet started aborts nothing.</summary>
        [Test]
        public void Tick_ViolationBeforeStart_DoesNotCallOnAbort()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("door_locked", false);
            var agent = kit.Agent(AgentTestKit.Enter());
            agent.Tick();
            kit.Blackboard.Set("door_locked", true);
            agent.Tick();

            Assert.That(kit.Log, Has.None.StartsWith("OnAbort"));
        }

        /// <summary>A blackboard change raises BlackboardChanged with a snapshot.</summary>
        [Test]
        public void Tick_BlackboardChanged_RaisesBlackboardChanged()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Running, TaskStatus.Running);
            var agent = kit.Agent(AgentTestKit.Patrol());
            agent.Tick();
            kit.Blackboard.Set("noise", 1);
            agent.Tick();

            Assert.That(kit.Snapshots.Last().ContainsKey("noise"), Is.True);
        }

        /// <summary>Two agents with the same seed and inputs produce the same tasks.</summary>
        [Test]
        public void Tick_TwoAgentsSameSeed_ProduceSameResults()
        {
            Assert.That(Run(), Is.EqualTo(Run()));
        }

        private static string[] Run()
        {
            var kit = new AgentTestKit();
            var wander = new HtnGraph.Domain.CompoundTask("wander", "Wander");
            wander.AddMethod(AgentTestKit.Method("wander.left", null, null, AgentTestKit.Primitive("left")));
            wander.AddMethod(AgentTestKit.Method("wander.right", null, null, AgentTestKit.Primitive("right")));
            wander.AddMethod(AgentTestKit.Method("wander.stay", null, null, AgentTestKit.Primitive("stay")));
            var agent = kit.Agent(new RandomStrategy(7), null, wander);
            return Enumerable.Range(0, 12).Select(_ => agent.Tick().Task.Id).ToArray();
        }
    }
}
