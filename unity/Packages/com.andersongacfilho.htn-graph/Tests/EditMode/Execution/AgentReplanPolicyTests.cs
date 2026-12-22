namespace HtnGraph.Tests.Execution
{
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using NUnit.Framework;

    /// <summary>Tests of the replan policy inside the agent tick.</summary>
    public class AgentReplanPolicyTests
    {
        /// <summary>The default policy replans an unjustified method at once.</summary>
        [Test]
        public void Tick_DefaultPolicy_ReplansOnUnjustifiedMethod()
        {
            var kit = DetourKit();
            var agent = kit.Agent(AgentTestKit.ReachExit());
            agent.Tick();
            kit.Blackboard.Set("route_is_dangerous", false);

            Assert.That(agent.Tick().ReplanTrigger, Is.EqualTo(ReplanTrigger.UnjustifiedMethod));
        }

        /// <summary>An infeasible task never consults the policy.</summary>
        [Test]
        public void Tick_InfeasibleTask_DoesNotConsultPolicy()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("door_locked", false);
            kit.Script("walk", TaskStatus.Running);
            var policy = new CountingPolicy(ReplanDecision.Continue);
            var agent = kit.Agent(new HtnAgentOptions(replanPolicy: policy), AgentTestKit.Enter());
            agent.Tick();
            kit.Blackboard.Set("door_locked", true);
            agent.Tick();

            Assert.That(policy.Calls, Is.Zero);
        }

        /// <summary>When the policy continues, the current task keeps running.</summary>
        [Test]
        public void Tick_PolicyContinues_ExecutesCurrentTask()
        {
            var result = Flip(new PersistenceReplanPolicy(3), 1).Last();

            Assert.That((result.Task.Id, result.Replanned), Is.EqualTo(("take_detour", false)));
        }

        /// <summary>A continued tick reports the violation and the policy's outcome.</summary>
        [Test]
        public void Tick_PolicyContinues_ReportsViolationAndOutcome()
        {
            var result = Flip(new PersistenceReplanPolicy(3), 1).Last();

            Assert.That((result.Violation != null, result.PolicyOutcome?.Decision), Is.EqualTo((true, (ReplanDecision?)ReplanDecision.Continue)));
        }

        /// <summary>The same violation on three ticks counts three.</summary>
        [Test]
        public void Tick_SameViolationThreeTicks_ConsecutiveTicksIsThree()
        {
            Assert.That(Flip(new PersistenceReplanPolicy(5), 3).Last().PolicyOutcome?.ConsecutiveTicks, Is.EqualTo(3));
        }

        /// <summary>A different violation restarts the count at 1.</summary>
        [Test]
        public void Tick_DifferentViolation_ResetsConsecutiveTicksToOne()
        {
            var kit = DetourKit();
            kit.Blackboard.Set("night", true);
            var outer = new CompoundTask("shift", "Shift");
            outer.AddMethod(AgentTestKit.Method("shift.night", null, AgentTestKit.Is("night", true), AgentTestKit.ReachExit()));
            var agent = kit.Agent(new HtnAgentOptions(replanPolicy: new PersistenceReplanPolicy(10)), outer);
            agent.Tick();
            kit.Blackboard.Set("route_is_dangerous", false);
            agent.Tick();
            agent.Tick();
            kit.Blackboard.Set("night", false);

            Assert.That(agent.Tick().PolicyOutcome?.ConsecutiveTicks, Is.EqualTo(1));
        }

        /// <summary>A tick without the violation restarts the count.</summary>
        [Test]
        public void Tick_ViolationClears_ResetsConsecutiveTicksToZero()
        {
            var kit = DetourKit();
            var agent = kit.Agent(new HtnAgentOptions(replanPolicy: new PersistenceReplanPolicy(10)), AgentTestKit.ReachExit());
            agent.Tick();
            kit.Blackboard.Set("route_is_dangerous", false);
            agent.Tick();
            agent.Tick();
            kit.Blackboard.Set("route_is_dangerous", true);
            var cleared = agent.Tick();
            kit.Blackboard.Set("route_is_dangerous", false);

            Assert.That((cleared.PolicyOutcome.HasValue, agent.Tick().PolicyOutcome?.ConsecutiveTicks), Is.EqualTo((false, (int?)1)));
        }

        /// <summary>The agent installs exactly the candidate the policy evaluated.</summary>
        [Test]
        public void Tick_PolicyReplans_InstallsEvaluatedCandidate()
        {
            var kit = DetourKit();
            var policy = new CandidatePolicy();
            var agent = kit.Agent(new HtnAgentOptions(replanPolicy: policy), AgentTestKit.ReachExit());
            agent.Tick();
            kit.Blackboard.Set("route_is_dangerous", false);
            kit.Script("walk_direct", TaskStatus.Running);
            agent.Tick();

            Assert.That(agent.Plan.Tasks, Is.EqualTo(policy.Candidate.Plan.Tasks));
        }

        /// <summary>A replan resets the policy once.</summary>
        [Test]
        public void Tick_PolicyReplans_CallsResetOnce()
        {
            var kit = DetourKit();
            var policy = new CountingPolicy(ReplanDecision.Replan);
            var agent = kit.Agent(new HtnAgentOptions(replanPolicy: policy), AgentTestKit.ReachExit());
            agent.Tick();
            var before = policy.Resets;
            kit.Blackboard.Set("route_is_dangerous", false);
            agent.Tick();

            Assert.That(policy.Resets - before, Is.EqualTo(1));
        }

        private static AgentTestKit DetourKit()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("route_is_dangerous", true);
            kit.Script("take_detour", Enumerable.Repeat(TaskStatus.Running, 10).ToArray());
            return kit;
        }

        private static AgentTickResult[] Flip(IReplanPolicy policy, int ticksAfterFlip)
        {
            var kit = DetourKit();
            var agent = kit.Agent(new HtnAgentOptions(replanPolicy: policy), AgentTestKit.ReachExit());
            agent.Tick();
            kit.Blackboard.Set("route_is_dangerous", false);
            return Enumerable.Range(0, ticksAfterFlip).Select(_ => agent.Tick()).ToArray();
        }

        private sealed class CountingPolicy : IReplanPolicy
        {
            private readonly ReplanDecision _decision;

            public CountingPolicy(ReplanDecision decision)
            {
                _decision = decision;
            }

            public int Calls { get; private set; }

            public int Resets { get; private set; }

            public ReplanDecision ShouldReplan(ReplanPolicyContext context)
            {
                Calls++;
                return _decision;
            }

            public void Reset()
            {
                Resets++;
            }
        }

        private sealed class CandidatePolicy : IReplanPolicy
        {
            public ReplanCandidate Candidate { get; private set; }

            public ReplanDecision ShouldReplan(ReplanPolicyContext context)
            {
                Candidate = context.GetCandidate();
                return ReplanDecision.Replan;
            }

            public void Reset()
            {
            }
        }
    }
}
