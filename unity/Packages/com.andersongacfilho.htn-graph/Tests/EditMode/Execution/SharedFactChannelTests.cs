namespace HtnGraph.Tests.Execution
{
    using HtnGraph.Execution;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of shared facts: delivery, key filter, unchanged values, isolation and unsubscription.</summary>
    public class SharedFactChannelTests
    {
        /// <summary>A listening agent writes the fact into its blackboard.</summary>
        [Test]
        public void Raise_ListeningAgent_WritesBlackboard()
        {
            var kit = new AgentTestKit();
            var channel = new SharedFactChannel();
            kit.Agent(AgentTestKit.Patrol()).ListenTo(channel);
            channel.Raise("alarm_raised", true);

            Assert.That(kit.Blackboard["alarm_raised"], Is.EqualTo(WorldValue.FromBool(true)));
        }

        /// <summary>A key outside the accepted keys is ignored.</summary>
        [Test]
        public void Raise_KeyNotAccepted_DoesNotWrite()
        {
            var kit = new AgentTestKit();
            var channel = new SharedFactChannel();
            kit.Agent(AgentTestKit.Patrol()).ListenTo(channel, new[] { "alarm_raised" });
            channel.Raise("door_open", true);

            Assert.That(kit.Blackboard.ContainsKey("door_open"), Is.False);
        }

        /// <summary>A value already present is not rewritten.</summary>
        [Test]
        public void Raise_SameValueAlreadyPresent_DoesNotChangeVersion()
        {
            var kit = new AgentTestKit();
            var channel = new SharedFactChannel();
            kit.Blackboard.Set("alarm_raised", true);
            kit.Agent(AgentTestKit.Patrol()).ListenTo(channel);
            var version = kit.Blackboard.Version;
            channel.Raise("alarm_raised", true);

            Assert.That(kit.Blackboard.Version, Is.EqualTo(version));
        }

        /// <summary>The agent validates on the tick after a fact arrives.</summary>
        [Test]
        public void Raise_NextTick_TriggersValidation()
        {
            var kit = new AgentTestKit();
            var channel = new SharedFactChannel();
            kit.Script("walk", TaskStatus.Running, TaskStatus.Running);
            var agent = kit.Agent(AgentTestKit.Patrol());
            agent.ListenTo(channel);
            agent.Tick();
            channel.Raise("alarm_raised", true);
            agent.Tick();

            Assert.That(kit.Validations, Is.EqualTo(1));
        }

        /// <summary>Raising a fact plans nothing by itself.</summary>
        [Test]
        public void Raise_NoTick_DoesNotPlan()
        {
            var kit = new AgentTestKit();
            var channel = new SharedFactChannel();
            kit.Agent(AgentTestKit.Patrol()).ListenTo(channel);
            channel.Raise("alarm_raised", true);

            Assert.That(kit.Changes, Is.Empty);
        }

        /// <summary>Disposing the handle stops the writes.</summary>
        [Test]
        public void ListenTo_DisposeHandle_StopsWriting()
        {
            var kit = new AgentTestKit();
            var channel = new SharedFactChannel();
            kit.Agent(AgentTestKit.Patrol()).ListenTo(channel).Dispose();
            channel.Raise("alarm_raised", true);

            Assert.That(kit.Blackboard.ContainsKey("alarm_raised"), Is.False);
        }

        /// <summary>Disposing the agent unsubscribes it.</summary>
        [Test]
        public void Dispose_Agent_StopsWriting()
        {
            var kit = new AgentTestKit();
            var channel = new SharedFactChannel();
            var agent = kit.Agent(AgentTestKit.Patrol());
            agent.ListenTo(channel);
            agent.Dispose();

            Assert.That(channel.FactRaised.HasSubscribers, Is.False);
        }

        /// <summary>A fact on another channel does not reach the agent.</summary>
        [Test]
        public void Raise_OtherChannel_DoesNotReachAgent()
        {
            var kit = new AgentTestKit();
            var other = new SharedFactChannel();
            kit.Agent(AgentTestKit.Patrol()).ListenTo(new SharedFactChannel());
            other.Raise("alarm_raised", true);

            Assert.That(kit.Blackboard.ContainsKey("alarm_raised"), Is.False);
        }

        /// <summary>An agent listening to two channels receives facts from both.</summary>
        [Test]
        public void ListenTo_TwoChannels_ReceivesBoth()
        {
            var kit = new AgentTestKit();
            var first = new SharedFactChannel();
            var second = new SharedFactChannel();
            var agent = kit.Agent(AgentTestKit.Patrol());
            agent.ListenTo(first);
            agent.ListenTo(second);
            first.Raise("alarm_raised", true);
            second.Raise("door_open", true);

            Assert.That(kit.Blackboard.ContainsKey("alarm_raised") && kit.Blackboard.ContainsKey("door_open"), Is.True);
        }
    }
}
