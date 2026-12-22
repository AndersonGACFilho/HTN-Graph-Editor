namespace HtnGraph.Tests.Execution
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using NUnit.Framework;
    using static ReplanDomains;

    /// <summary>Tests of the agent in partial replanning mode.</summary>
    public class AgentPartialReplanTests
    {
        /// <summary>A failed action keeps the plan until the next tick.</summary>
        [Test]
        public void Tick_ActionFails_KeepsPlanUntilNextTick()
        {
            var kit = PartialKit();
            kit.Script("go_shelf", TaskStatus.Failure);

            Assert.That(kit.Agent(Deliver()).Tick().RemainingPlan.First().Id, Is.EqualTo("go_shelf"));
        }

        /// <summary>The next tick redecomposes the method containing the failed action.</summary>
        [Test]
        public void Tick_AfterActionFailed_ReplansContainingMethod()
        {
            var kit = PartialKit();
            kit.Script("go_shelf", TaskStatus.Failure);
            var agent = kit.Agent(Deliver());
            agent.Tick();
            var result = agent.Tick();

            Assert.That((result.Replan.Scope, result.Replan.TargetCompoundId, result.Task.Id), Is.EqualTo((ReplanScope.Partial, "get_package", "go_truck")));
        }

        /// <summary>A violation repaired by a splice reports a partial scope.</summary>
        [Test]
        public void Tick_InfeasibleTask_ReportsPartialScope()
        {
            Assert.That(ShelfBlockedWhileRunning(PartialKit()).Replan.Scope, Is.EqualTo(ReplanScope.Partial));
        }

        /// <summary>When every level fails, the agent replans from the roots.</summary>
        [Test]
        public void Tick_PartialFails_FallsBackToFullReplan()
        {
            var kit = PartialKit(truckAway: true);
            kit.Script("go_shelf", TaskStatus.Failure);
            var agent = kit.Agent(Deliver());
            agent.Tick();

            Assert.That(agent.Tick().Replan.Scope, Is.EqualTo(ReplanScope.Full));
        }

        /// <summary>Rule 13: a failed climb and a failed full replan stop the agent with NoPlan.</summary>
        [Test]
        public void Tick_FullFallbackFails_StopsWithNoPlan()
        {
            Assert.That(ShelfBlockedWhileRunning(PartialKit(truckAway: true)).StopReason, Is.EqualTo(AgentStopReason.NoPlan));
        }

        /// <summary>Rule 12: the replaced running action is aborted once.</summary>
        [Test]
        public void Tick_RunningActionReplaced_CallsOnAbortOnce()
        {
            var kit = PartialKit();
            ShelfBlockedWhileRunning(kit);

            Assert.That(kit.Log.Count(call => call == "OnAbort:go_shelf"), Is.EqualTo(1));
        }

        /// <summary>A partial success announces only the inserted records.</summary>
        [Test]
        public void Tick_PartialSuccess_RaisesPlanDecidedWithInsertedRecordsOnly()
        {
            var kit = PartialKit();
            kit.Script("go_shelf", TaskStatus.Running);
            var agent = kit.Agent(Deliver());
            agent.Tick();
            var decided = new List<IReadOnlyList<MethodDecomposition>>();
            agent.Planner.PlanDecided.Subscribe(decided.Add);
            kit.Blackboard.Set("shelf_blocked", true);
            agent.Tick();

            Assert.That(decided.Single().Select(d => d.Method.Id + "[" + d.StartIndex + "," + d.EndIndex + ")d" + d.Depth),
                Is.EqualTo(new[] { "get_package.from_truck[0,2)d1" }));
        }

        /// <summary>In Full mode a failure clears the plan, as in the spec.</summary>
        [Test]
        public void Tick_FullMode_ActionFailedClearsPlan()
        {
            var kit = new AgentTestKit();
            Seed(kit, false);
            kit.Script("go_shelf", TaskStatus.Failure);

            Assert.That(kit.Agent(Deliver()).Tick().RemainingPlan, Is.Empty);
        }

        /// <summary>New roots replan fully.</summary>
        [Test]
        public void Tick_RootsChanged_ReplansFully()
        {
            var kit = PartialKit();
            var deliver = Deliver();
            var agent = kit.Agent(deliver);
            agent.Tick();
            agent.SetRootTasks(new ITask[] { deliver });

            Assert.That(agent.Tick().Replan.Scope, Is.EqualTo(ReplanScope.Full));
        }

        private static AgentTestKit PartialKit(bool truckAway = false)
        {
            var kit = new AgentTestKit { Mode = ReplanMode.Partial };
            Seed(kit, truckAway);
            return kit;
        }

        private static void Seed(AgentTestKit kit, bool truckAway)
        {
            foreach (var fact in DeliverState(truckAway).GetEntries())
            {
                kit.Blackboard.Set(fact.Key, fact.Value);
            }
        }

        private static AgentTickResult ShelfBlockedWhileRunning(AgentTestKit kit)
        {
            kit.Script("go_shelf", TaskStatus.Running);
            var agent = kit.Agent(Deliver());
            agent.Tick();
            kit.Blackboard.Set("shelf_blocked", true);
            return agent.Tick();
        }
    }
}
