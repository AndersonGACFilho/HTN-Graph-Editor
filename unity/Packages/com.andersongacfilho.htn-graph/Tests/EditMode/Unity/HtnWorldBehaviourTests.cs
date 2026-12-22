namespace HtnGraph.Tests.Unity
{
    using System.Collections.Generic;
    using HtnGraph.Unity;
    using NUnit.Framework;
    using UnityEngine;

    /// <summary>Tests of the world component: discovery, queue processing and shared facts.</summary>
    public class HtnWorldBehaviourTests
    {
        private readonly List<Object> _created = new List<Object>();

        /// <summary>Destroys what the test created.</summary>
        [TearDown]
        public void TearDown()
        {
            foreach (var created in _created)
            {
                if (created != null)
                {
                    Object.DestroyImmediate(created);
                }
            }

            _created.Clear();
        }

        /// <summary>The registry holds the attributed actions found by discovery.</summary>
        [Test]
        public void Awake_RegistersDiscoveredActions()
        {
            Assert.That(World().Actions.Contains(ProbeAction.Id), Is.True);
        }

        /// <summary>A frame serves a queued agent, which then executes.</summary>
        [Test]
        public void Update_ProcessesPlanningQueue()
        {
            var world = World();
            var agent = Agent(world);
            agent.TickNow();
            world.RunFrame();

            Assert.That(agent.TickNow().Task.Id, Is.EqualTo("step_one"));
        }

        /// <summary>A raised fact reaches a listening agent.</summary>
        [Test]
        public void RaiseFact_ReachesListeningAgent()
        {
            var world = World();
            var agent = Agent(world);
            agent.Initialize();
            world.RaiseFact("alarm_raised", true);

            Assert.That(agent.Agent.Blackboard.ContainsKey("alarm_raised"), Is.True);
        }

        private HtnWorldBehaviour World()
        {
            var gameObject = new GameObject("World");
            _created.Add(gameObject);
            return gameObject.AddComponent<HtnWorldBehaviour>();
        }

        private HtnAgentBehaviour Agent(HtnWorldBehaviour world)
        {
            var gameObject = new GameObject("Npc");
            _created.Add(gameObject);
            var domain = ScriptableObject.CreateInstance<TestDomainSource>();
            _created.Add(domain);
            var behaviour = gameObject.AddComponent<HtnAgentBehaviour>();
            TestFields.Set(behaviour, "_domain", domain);
            TestFields.Set(behaviour, "_world", world);
            TestFields.Set(behaviour, "_logEnabled", false);
            behaviour.SetRootTasks("work");
            return behaviour;
        }
    }
}
