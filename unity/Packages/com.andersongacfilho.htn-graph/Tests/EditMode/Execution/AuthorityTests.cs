namespace HtnGraph.Tests.Execution
{
    using System.Linq;
    using HtnGraph.Execution;
    using NUnit.Framework;

    /// <summary>Tests of authority: skipped ticks, abort on loss, replan on gain and the queue.</summary>
    public class AuthorityTests
    {
        /// <summary>Without authority the planner is never called.</summary>
        [Test]
        public void Tick_WithoutAuthority_DoesNotPlan()
        {
            var authority = new SwitchableAuthority { HasAuthority = false };
            var agent = new AgentTestKit().Agent(new HtnAgentOptions(authority: authority), AgentTestKit.Patrol());
            var plans = 0;
            agent.Planner.PlanBuilt.Subscribe(_ => plans++);
            agent.Tick();

            Assert.That(plans, Is.EqualTo(0));
        }

        /// <summary>Without authority no action is called.</summary>
        [Test]
        public void Tick_WithoutAuthority_DoesNotExecute()
        {
            var kit = new AgentTestKit();
            kit.Agent(new HtnAgentOptions(authority: new SwitchableAuthority { HasAuthority = false }), AgentTestKit.Patrol()).Tick();

            Assert.That(kit.Log, Is.Empty);
        }

        /// <summary>The result reports the skipped tick.</summary>
        [Test]
        public void Tick_WithoutAuthority_ReportsSkipped()
        {
            var agent = new AgentTestKit().Agent(
                new HtnAgentOptions(authority: new SwitchableAuthority { HasAuthority = false }), AgentTestKit.Patrol());

            Assert.That(agent.Tick().SkippedWithoutAuthority, Is.True);
        }

        /// <summary>Losing authority aborts the running action once, however many ticks follow.</summary>
        [Test]
        public void Tick_LosesAuthorityWhileRunning_CallsOnAbortOnce()
        {
            var kit = new AgentTestKit();
            var authority = new SwitchableAuthority();
            kit.Script("walk", TaskStatus.Running);
            var agent = kit.Agent(new HtnAgentOptions(authority: authority), AgentTestKit.Patrol());
            agent.Tick();
            authority.HasAuthority = false;
            AgentTestKit.TickTimes(agent, 3);

            Assert.That(kit.Log.Count(call => call == "OnAbort:walk"), Is.EqualTo(1));
        }

        /// <summary>Losing authority drops the plan.</summary>
        [Test]
        public void Tick_LosesAuthority_ClearsPlan()
        {
            var authority = new SwitchableAuthority();
            var agent = new AgentTestKit().Agent(new HtnAgentOptions(authority: authority), AgentTestKit.Patrol());
            agent.Tick();
            authority.HasAuthority = false;
            agent.Tick();

            Assert.That(agent.Plan.Tasks, Is.Empty);
        }

        /// <summary>Regaining authority replans with AuthorityGained.</summary>
        [Test]
        public void Tick_RegainsAuthority_ReplansWithAuthorityGained()
        {
            var authority = new SwitchableAuthority();
            var agent = new AgentTestKit().Agent(new HtnAgentOptions(authority: authority), AgentTestKit.Patrol());
            agent.Tick();
            authority.HasAuthority = false;
            agent.Tick();
            authority.HasAuthority = true;

            Assert.That(agent.Tick().ReplanTrigger, Is.EqualTo(ReplanTrigger.AuthorityGained));
        }

        /// <summary>Ticks without authority do not count toward a stall.</summary>
        [Test]
        public void Tick_WithoutAuthority_DoesNotCountStall()
        {
            var kit = new AgentTestKit();
            var authority = new SwitchableAuthority();
            kit.Script("walk", TaskStatus.Failure);
            var agent = kit.Agent(new HtnAgentOptions(stallLimit: 2, authority: authority), AgentTestKit.Patrol());
            agent.Tick();
            authority.HasAuthority = false;
            AgentTestKit.TickTimes(agent, 3);

            Assert.That(agent.IsStopped, Is.False);
        }

        /// <summary>Shared facts are written while the agent lacks authority.</summary>
        [Test]
        public void Tick_WithoutAuthority_SharedFactStillWritten()
        {
            var kit = new AgentTestKit();
            var channel = new SharedFactChannel();
            var agent = kit.Agent(new HtnAgentOptions(authority: new SwitchableAuthority { HasAuthority = false }), AgentTestKit.Patrol());
            agent.ListenTo(channel);
            agent.Tick();
            channel.Raise("alarm_raised", true);

            Assert.That(kit.Blackboard.ContainsKey("alarm_raised"), Is.True);
        }

        /// <summary>A queued agent that lost authority is dropped without using the budget.</summary>
        [Test]
        public void ProcessFrame_QueuedAgentWithoutAuthority_IsDropped()
        {
            var queue = new PlanningQueue();
            var authority = new SwitchableAuthority();
            new AgentTestKit().Agent(new HtnAgentOptions(planningQueue: queue, authority: authority), AgentTestKit.Patrol()).Tick();
            authority.HasAuthority = false;
            var built = queue.ProcessFrame();

            Assert.That((built, queue.PendingCount), Is.EqualTo((0, 0)));
        }

        /// <summary>Options without an authority use the local one.</summary>
        [Test]
        public void Options_NoAuthorityGiven_UsesLocalAuthority()
        {
            Assert.That(new HtnAgentOptions().Authority, Is.SameAs(LocalAuthority.Instance));
        }

        /// <summary>The local authority always has authority.</summary>
        [Test]
        public void LocalAuthority_HasAuthority_ReturnsTrue()
        {
            Assert.That(LocalAuthority.Instance.HasAuthority, Is.True);
        }
    }
}
