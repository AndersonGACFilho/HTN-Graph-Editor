namespace HtnGraph.Tests.Diagnostics
{
    using System.Linq;
    using System.Text.RegularExpressions;
    using HtnGraph.Diagnostics;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Tests.Execution;
    using NUnit.Framework;

    /// <summary>Tests of the log lines produced from agent and planner events.</summary>
    public class AgentLoggingTests
    {
        /// <summary>The first tick logs a replan from no plan.</summary>
        [Test]
        public void Attach_FirstTick_LogsReplanningNoCurrentPlan()
        {
            var logger = Run(new AgentTestKit(), HtnLogLevel.Info, 1, AgentTestKit.Patrol());

            Assert.That(logger.Entries[0], Is.EqualTo((HtnLogLevel.Info, "[guard] Replanning: no current plan")));
        }

        /// <summary>The plan line lists the task ids.</summary>
        [Test]
        public void Attach_FirstTick_LogsPlanBuiltWithTaskIds()
        {
            var logger = Run(new AgentTestKit(), HtnLogLevel.Info, 1, AgentTestKit.Patrol());

            Assert.That(logger.Entries[1].Message, Does.Match(@"^\[guard\] Plan built in \d+\.\d{2} ms with 2 tasks: walk, look$"));
        }

        /// <summary>A violation line names kind, position, target, method and failed conditions.</summary>
        [Test]
        public void Attach_Violation_LogsKindPositionTargetMethodAndConditions()
        {
            var logger = CaseThree(new AgentTestKit());

            Assert.That(
                Messages(logger),
                Does.Contain("[guard] Replanning: UnjustifiedMethod at plan position 0, target reach_exit, method reach_exit.safe_route, failed [route_is_dangerous = true]"));
        }

        /// <summary>A failing action logs that the plan was discarded.</summary>
        [Test]
        public void Attach_ActionFailed_LogsFailedPlanDiscarded()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Failure);

            Assert.That(Messages(Run(kit, HtnLogLevel.Info, 1, AgentTestKit.Patrol())), Does.Contain("[guard] Task walk failed; plan discarded"));
        }

        /// <summary>An abort is logged.</summary>
        [Test]
        public void Attach_Abort_LogsTaskAborted()
        {
            Assert.That(Messages(CaseThree(new AgentTestKit())), Does.Contain("[guard] Task take_detour aborted"));
        }

        /// <summary>An empty plan is a warning.</summary>
        [Test]
        public void Attach_EmptyPlan_LogsPlanIsEmptyAsWarning()
        {
            var logger = Run(new AgentTestKit(), HtnLogLevel.Info, 1, AgentTestKit.Sequence("idle"));

            Assert.That(logger.Entries, Does.Contain((HtnLogLevel.Warning, "[guard] Plan is empty")));
        }

        /// <summary>Roots the planner could not plan are a warning.</summary>
        [Test]
        public void Attach_UnplannedRoot_LogsRootsLeftOut()
        {
            var logger = Run(new AgentTestKit(), HtnLogLevel.Info, 1, AgentTestKit.Impossible());

            Assert.That(logger.Entries, Does.Contain((HtnLogLevel.Warning, "[guard] Roots left out: [impossible]")));
        }

        /// <summary>A no-plan stop is a warning.</summary>
        [Test]
        public void Attach_StopNoPlan_LogsWarning()
        {
            var logger = Run(new AgentTestKit(), HtnLogLevel.Info, 1, AgentTestKit.Impossible());

            Assert.That(logger.Entries, Does.Contain((HtnLogLevel.Warning, "[guard] Stopped: no plan")));
        }

        /// <summary>A goal stop is info.</summary>
        [Test]
        public void Attach_StopGoalReached_LogsInfo()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("at_goal", true);
            var agent = kit.Agent(new HtnAgentOptions(AgentTestKit.Is("at_goal", true)), AgentTestKit.Patrol());
            var logger = new RecordingHtnLogger();
            AgentLogging.Attach(agent, logger);
            agent.Tick();

            Assert.That(logger.Entries, Does.Contain((HtnLogLevel.Info, "[guard] Stopped: goal reached")));
        }

        /// <summary>A stall stop names the stall limit.</summary>
        [Test]
        public void Attach_StopStalled_LogsStallLimit()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Failure, TaskStatus.Failure);
            var agent = kit.Agent(new HtnAgentOptions(stallLimit: 2), AgentTestKit.Patrol());
            var logger = new RecordingHtnLogger();
            AgentLogging.Attach(agent, logger);
            AgentTestKit.TickTimes(agent, 2);

            Assert.That(logger.Entries, Does.Contain((HtnLogLevel.Warning, "[guard] Stopped: stalled after 2 failing ticks")));
        }

        /// <summary>Debug logs the feasible and offered methods of each expansion.</summary>
        [Test]
        public void Attach_DebugEnabled_LogsFeasibleAndOffered()
        {
            var logger = Run(new AgentTestKit(), HtnLogLevel.Debug, 1, AgentTestKit.Patrol());

            Assert.That(Messages(logger), Does.Contain("[guard] Task patrol at depth 0: feasible [patrol.loop], offered [patrol.loop]"));
        }

        /// <summary>Debug logs each backtrack.</summary>
        [Test]
        public void Attach_DebugEnabled_LogsBacktracking()
        {
            var logger = Run(new AgentTestKit(), HtnLogLevel.Debug, 1, Choose());

            Assert.That(Messages(logger), Does.Contain("[guard] Task choose: method choose.first failed, backtracking"));
        }

        /// <summary>Debug logs each infeasible method with its failed conditions.</summary>
        [Test]
        public void Attach_DebugEnabled_LogsInfeasibleMethodConditions()
        {
            var logger = Run(new AgentTestKit(), HtnLogLevel.Debug, 1, AgentTestKit.Impossible());

            Assert.That(Messages(logger), Does.Contain("[guard] Task impossible: method impossible.never not feasible, failed [never = true]"));
        }

        /// <summary>Debug logs a rejected primitive with its failed preconditions.</summary>
        [Test]
        public void Attach_DebugEnabled_LogsRejectedPrimitive()
        {
            var logger = Run(new AgentTestKit(), HtnLogLevel.Debug, 1, Choose());

            Assert.That(Messages(logger), Does.Contain("[guard] Primitive blocked: preconditions do not hold [never = true]"));
        }

        /// <summary>Without Debug the planner trace is not subscribed.</summary>
        [Test]
        public void Attach_DebugDisabled_DoesNotSubscribeTrace()
        {
            var agent = new AgentTestKit().Agent(AgentTestKit.Patrol());
            AgentLogging.Attach(agent, new RecordingHtnLogger(HtnLogLevel.Info));

            Assert.That(agent.Planner.TraceRecorded.HasSubscribers, Is.False);
        }

        /// <summary>Disabled Info lines are never written.</summary>
        [Test]
        public void Attach_InfoDisabled_DoesNotFormat()
        {
            var kit = new AgentTestKit();
            kit.Script("walk", TaskStatus.Failure);
            var logger = Run(kit, HtnLogLevel.Warning, 2, AgentTestKit.Patrol());

            Assert.That(logger.Entries.Where(entry => entry.Level == HtnLogLevel.Info), Is.Empty);
        }

        /// <summary>Rule 7: conformance case 3 at Info gives the documented lines in order.</summary>
        [Test]
        public void Attach_CaseThree_LinesInDocumentedOrder()
        {
            var logger = CaseThree(new AgentTestKit { AgentId = "robot_1" });

            Assert.That(Messages(logger).Select(m => Regex.Replace(m, @"in \d+\.\d{2} ms", "in X ms")), Is.EqualTo(new[]
            {
                "[robot_1] Replanning: no current plan",
                "[robot_1] Plan built in X ms with 2 tasks: take_detour, cross_detour",
                "[robot_1] Replanning: UnjustifiedMethod at plan position 0, target reach_exit, method reach_exit.safe_route, failed [route_is_dangerous = true]",
                "[robot_1] Plan built in X ms with 1 tasks: walk_direct",
                "[robot_1] Task take_detour aborted",
            }));
        }

        /// <summary>A partial replan logs its target, level, exclusion and splice.</summary>
        [Test]
        public void Attach_PartialReplan_LogsSplice()
        {
            var kit = new AgentTestKit { Mode = ReplanMode.Partial };
            foreach (var fact in ReplanDomains.DeliverState().GetEntries())
            {
                kit.Blackboard.Set(fact.Key, fact.Value);
            }

            kit.Script("go_shelf", TaskStatus.Running);
            var agent = kit.Agent(ReplanDomains.Deliver());
            var logger = new RecordingHtnLogger();
            AgentLogging.Attach(agent, logger);
            agent.Tick();
            kit.Blackboard.Set("shelf_blocked", true);
            agent.Tick();

            Assert.That(Messages(logger), Does.Contain("[guard] Partial replan: InfeasibleTask -> get_package (level 0), excluded get_package.from_shelf, spliced 2 -> 2 at 0"));
        }

        /// <summary>Every line starts with the agent id.</summary>
        [Test]
        public void Attach_LinesPrefixedWithAgentId()
        {
            var logger = Run(new AgentTestKit(), HtnLogLevel.Debug, 3, AgentTestKit.Patrol());

            Assert.That(Messages(logger), Has.All.StartsWith("[guard] "));
        }

        /// <summary>Disposing the handle stops all lines.</summary>
        [Test]
        public void Dispose_Handle_StopsLogging()
        {
            var agent = new AgentTestKit().Agent(AgentTestKit.Patrol());
            var logger = new RecordingHtnLogger(HtnLogLevel.Debug);
            AgentLogging.Attach(agent, logger).Dispose();
            agent.Tick();

            Assert.That(logger.Entries, Is.Empty);
        }

        /// <summary>Disposing twice does nothing.</summary>
        [Test]
        public void Dispose_Twice_DoesNotThrow()
        {
            var handle = AgentLogging.Attach(new AgentTestKit().Agent(AgentTestKit.Patrol()), new RecordingHtnLogger());
            handle.Dispose();

            Assert.DoesNotThrow(() => handle.Dispose());
        }

        private static RecordingHtnLogger Run(AgentTestKit kit, HtnLogLevel level, int ticks, params ITask[] roots)
        {
            var agent = kit.Agent(roots);
            var logger = new RecordingHtnLogger(level);
            AgentLogging.Attach(agent, logger);
            AgentTestKit.TickTimes(agent, ticks);
            return logger;
        }

        private static RecordingHtnLogger CaseThree(AgentTestKit kit)
        {
            kit.Blackboard.Set("route_is_dangerous", true);
            kit.Script("take_detour", TaskStatus.Running);
            var agent = kit.Agent(AgentTestKit.ReachExit());
            var logger = new RecordingHtnLogger(HtnLogLevel.Info);
            AgentLogging.Attach(agent, logger);
            agent.Tick();
            kit.Blackboard.Set("route_is_dangerous", false);
            agent.Tick();
            return logger;
        }

        private static CompoundTask Choose()
        {
            var choose = new CompoundTask("choose", "Choose");
            choose.AddMethod(AgentTestKit.Method("choose.first", null, null, AgentTestKit.Primitive("blocked", AgentTestKit.Is("never", true))));
            choose.AddMethod(AgentTestKit.Method("choose.second", null, null, AgentTestKit.Primitive("walk")));
            return choose;
        }

        private static string[] Messages(RecordingHtnLogger logger)
        {
            return logger.Entries.Select(entry => entry.Message).ToArray();
        }
    }
}
