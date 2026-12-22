namespace HtnGraph.Tests.Architecture
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.Tests.Execution;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Two worlds (agents, channel, queue) in one process, sharing a read-only domain.</summary>
    public class TwoWorldsTests
    {
        /// <summary>Interleaved worlds give the same tick results as each world run alone.</summary>
        [Test]
        public void TwoWorlds_InterleavedTicks_MatchIsolatedRuns()
        {
            var watch = AgentTestKit.Watch();
            var domain = Domain(watch);
            var aloneFirst = new World(domain, watch, alarmFrame: 3);
            var aloneSecond = new World(domain, watch, alarmFrame: 5);
            for (var frame = 0; frame < 10; frame++)
            {
                aloneFirst.Frame(frame);
            }

            for (var frame = 0; frame < 10; frame++)
            {
                aloneSecond.Frame(frame);
            }

            var first = new World(domain, watch, alarmFrame: 3);
            var second = new World(domain, watch, alarmFrame: 5);
            for (var frame = 0; frame < 10; frame++)
            {
                first.Frame(frame);
                second.Frame(frame);
            }

            Assert.That(first.Results.Concat(second.Results), Is.EqualTo(aloneFirst.Results.Concat(aloneSecond.Results)));
        }

        /// <summary>A fact raised in one world never reaches the other's blackboards.</summary>
        [Test]
        public void TwoWorlds_FactRaisedInFirst_AbsentFromSecond()
        {
            var watch = AgentTestKit.Watch();
            var domain = Domain(watch);
            var first = new World(domain, watch, alarmFrame: -1);
            var second = new World(domain, watch, alarmFrame: -1);
            first.Channel.Raise("alarm_raised", true);

            Assert.That(second.Kits.Select(kit => kit.Blackboard["alarm_raised"]), Has.All.EqualTo(WorldValue.FromBool(false)));
        }

        /// <summary>Processing one world's queue serves none of the other's agents.</summary>
        [Test]
        public void TwoWorlds_QueueOfFirst_DoesNotServeSecond()
        {
            var watch = AgentTestKit.Watch();
            var domain = Domain(watch);
            var first = new World(domain, watch, alarmFrame: -1);
            var second = new World(domain, watch, alarmFrame: -1);
            first.TickAgents();
            second.TickAgents();
            first.Queue.ProcessFrame();

            Assert.That(second.Queue.PendingCount, Is.EqualTo(3));
        }

        /// <summary>Agents with the same seed in two worlds choose the same methods.</summary>
        [Test]
        public void TwoWorlds_SameSeedRandomStrategy_SameOrders()
        {
            var wander = Wander();
            var domain = Domain(wander);
            var first = new AgentTestKit().Agent(domain, new RandomStrategy(7), null, wander);
            var second = new AgentTestKit().Agent(domain, new RandomStrategy(7), null, wander);
            var firstTasks = new List<string>();
            var secondTasks = new List<string>();
            for (var i = 0; i < 12; i++)
            {
                firstTasks.Add(first.Tick().Task.Id);
                secondTasks.Add(second.Tick().Task.Id);
            }

            Assert.That(secondTasks, Is.EqualTo(firstTasks));
        }

        private static HtnGraph.Domain.Domain Domain(CompoundTask root)
        {
            return new HtnGraph.Domain.Domain("shared", "Shared", new[] { root });
        }

        private static CompoundTask Wander()
        {
            var wander = new CompoundTask("wander", "Wander");
            wander.AddMethod(AgentTestKit.Method("wander.left", null, null, AgentTestKit.Primitive("left")));
            wander.AddMethod(AgentTestKit.Method("wander.right", null, null, AgentTestKit.Primitive("right")));
            wander.AddMethod(AgentTestKit.Method("wander.stay", null, null, AgentTestKit.Primitive("stay")));
            return wander;
        }

        /// <summary>Three watchers, one channel and one queue of two plans per frame.</summary>
        private sealed class World
        {
            private readonly int _alarmFrame;
            private readonly List<HtnAgent> _agents = new List<HtnAgent>();

            public World(HtnGraph.Domain.Domain domain, CompoundTask watch, int alarmFrame)
            {
                _alarmFrame = alarmFrame;
                for (var i = 0; i < 3; i++)
                {
                    var kit = new AgentTestKit();
                    kit.Blackboard.Set("alarm_raised", false);
                    kit.Script("idle", Enumerable.Repeat(TaskStatus.Running, 20).ToArray());
                    var agent = kit.Agent(domain, new DepthFirstStrategy(), new HtnAgentOptions(planningQueue: Queue), watch);
                    agent.ListenTo(Channel);
                    Kits.Add(kit);
                    _agents.Add(agent);
                }
            }

            public SharedFactChannel Channel { get; } = new SharedFactChannel();

            public PlanningQueue Queue { get; } = new PlanningQueue(2);

            public List<AgentTestKit> Kits { get; } = new List<AgentTestKit>();

            public List<string> Results { get; } = new List<string>();

            public void Frame(int frame)
            {
                if (frame == _alarmFrame)
                {
                    Channel.Raise("alarm_raised", true);
                }

                Queue.ProcessFrame();
                TickAgents();
            }

            public void TickAgents()
            {
                foreach (var agent in _agents)
                {
                    var result = agent.Tick();
                    Results.Add(result.TickIndex + ":" + result.Task?.Id + ":" + result.ReplanTrigger + ":" + result.WaitingForPlanning);
                }
            }
        }
    }
}
