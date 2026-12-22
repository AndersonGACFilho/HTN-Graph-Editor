namespace HtnGraph.Tests.Unity
{
    using System.Collections.Generic;
    using System.Text.RegularExpressions;
    using HtnGraph.Execution;
    using HtnGraph.Tests.Support;
    using HtnGraph.Unity;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.TestTools;

    /// <summary>Tests of the agent component: setup, errors, sensing, services and cleanup.</summary>
    public class HtnAgentBehaviourTests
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

        /// <summary>A valid setup creates the agent.</summary>
        [Test]
        public void Start_ValidSetup_CreatesAgent()
        {
            var behaviour = Agent("Npc");
            behaviour.Initialize();

            Assert.That(behaviour.Agent, Is.Not.Null);
        }

        /// <summary>The inspector replan mode reaches the agent.</summary>
        [Test]
        public void Start_FullReplanMode_CreatesFullModeAgent()
        {
            var behaviour = Agent("Npc");
            behaviour.ReplanMode = ReplanMode.Full;
            behaviour.Initialize();

            Assert.That(behaviour.Agent.Options.ReplanMode, Is.EqualTo(ReplanMode.Full));
        }

        /// <summary>Hold ticks above 1 give the agent a persistence policy.</summary>
        [Test]
        public void Start_ReplanHoldTicksThree_UsesPersistencePolicy()
        {
            var behaviour = Agent("Npc");
            behaviour.ReplanHoldTicks = 3;
            behaviour.Initialize();

            Assert.That(behaviour.Agent.Options.ReplanPolicy, Is.InstanceOf<PersistenceReplanPolicy>());
        }

        /// <summary>A restart applies the new settings and keeps the blackboard.</summary>
        [Test]
        public void Restart_AfterStart_KeepsBlackboardFacts()
        {
            var behaviour = Agent("Npc");
            behaviour.Initialize();
            behaviour.Agent.Blackboard.Set("door_open", false);
            behaviour.ReplanMode = ReplanMode.Full;
            behaviour.Restart();

            Assert.That((behaviour.Agent.Options.ReplanMode, behaviour.Agent.Blackboard.TryGetValue("door_open", out var value) && value.Equals(WorldValue.FromBool(false))), Is.EqualTo((ReplanMode.Full, true)));
        }

        /// <summary>A missing domain is reported and disables the component.</summary>
        [Test]
        public void Start_MissingDomain_DisablesComponent()
        {
            var behaviour = Agent("Npc");
            TestFields.Set(behaviour, "_domain", null);
            LogAssert.Expect(LogType.Error, new Regex("has no domain source"));
            behaviour.Initialize();

            Assert.That(behaviour.enabled, Is.False);
        }

        /// <summary>An unknown root id is reported and disables the component.</summary>
        [Test]
        public void Start_UnknownRootId_DisablesComponent()
        {
            var behaviour = Agent("Npc");
            behaviour.SetRootTasks("missing");
            LogAssert.Expect(LogType.Error, new Regex("has no compound task 'missing'"));
            behaviour.Initialize();

            Assert.That(behaviour.enabled, Is.False);
        }

        /// <summary>Without a world the agent uses a private registry with the discovered actions.</summary>
        [Test]
        public void Start_NoWorldInScene_UsesPrivateRegistry()
        {
            var behaviour = Agent("Npc");

            Assert.That(behaviour.TickNow().Task.Id, Is.EqualTo("step_one"));
        }

        /// <summary>An authority component on the GameObject is used.</summary>
        [Test]
        public void Start_AuthorityComponentPresent_UsesIt()
        {
            var behaviour = Agent("Npc");
            behaviour.gameObject.AddComponent<TestAuthority>().Granted = false;

            Assert.That(behaviour.TickNow().SkippedWithoutAuthority, Is.True);
        }

        /// <summary>Sensors run before the tick, so the action sees their facts.</summary>
        [Test]
        public void TickNow_RunsSensorsBeforeTick()
        {
            var behaviour = Agent("Npc");
            behaviour.gameObject.AddComponent<TestSensor>();
            behaviour.TickNow();

            Assert.That(behaviour.Agent.Blackboard["sensed_at_tick"], Is.EqualTo(WorldValue.FromBool(true)));
        }

        /// <summary>The first tick executes the first primitive.</summary>
        [Test]
        public void TickNow_FirstTick_ExecutesFirstPrimitive()
        {
            var behaviour = Agent("Npc");

            Assert.That(behaviour.TickNow().Task.Id, Is.EqualTo("step_one"));
        }

        /// <summary>The Transform is registered as a service.</summary>
        [Test]
        public void TickNow_ActionGetsTransformFromContext()
        {
            var behaviour = Agent("Npc");
            behaviour.TickNow();

            Assert.That(behaviour.Agent.Blackboard["transform_name"], Is.EqualTo(WorldValue.FromString("Npc")));
        }

        /// <summary>Other components resolve through the GetComponent fallback.</summary>
        [Test]
        public void TickNow_ActionGetsComponentThroughFallback()
        {
            var behaviour = Agent("Npc");
            behaviour.gameObject.AddComponent<TestSensor>();
            behaviour.TickNow();

            Assert.That(behaviour.Agent.Blackboard["found_sensor"], Is.EqualTo(WorldValue.FromBool(true)));
        }

        /// <summary>An unknown id after Start throws.</summary>
        [Test]
        public void SetRootTasks_UnknownIdAfterStart_ThrowsKeyNotFoundException()
        {
            var behaviour = Agent("Npc");
            behaviour.Initialize();

            Assert.That(
                () => behaviour.SetRootTasks("missing"),
                Throws.TypeOf<KeyNotFoundException>().With.Message.EqualTo("Domain 'unity_test' has no compound task 'missing'."));
        }

        /// <summary>Destroying the component aborts the running action.</summary>
        [Test]
        public void OnDestroy_WhileRunning_CallsOnAbort()
        {
            var behaviour = Agent("Npc");
            behaviour.TickNow();
            behaviour.TickNow();
            behaviour.Shutdown();

            Assert.That(behaviour.Agent.Blackboard.ContainsKey("probe_aborted"), Is.True);
        }

        /// <summary>Destroying the component stops shared facts from reaching it.</summary>
        [Test]
        public void OnDestroy_StopsReceivingSharedFacts()
        {
            var world = World();
            var behaviour = Agent("Npc", world);
            behaviour.Initialize();
            behaviour.Shutdown();
            world.RaiseFact("alarm_raised", true);

            Assert.That(behaviour.Agent.Blackboard.ContainsKey("alarm_raised"), Is.False);
        }

        /// <summary>FixedInterval ticks at most once per frame, however much time the frame spans.</summary>
        [Test]
        public void Advance_FixedIntervalLongFrame_TicksOnce()
        {
            var behaviour = Agent("Npc");
            TestFields.Set(behaviour, "_tickMode", AgentTickMode.FixedInterval);
            behaviour.Initialize();
            behaviour.Advance(0.35f);

            Assert.That(behaviour.Agent.TickCount, Is.EqualTo(1));
        }

        /// <summary>The same hierarchy path gives the same seed.</summary>
        [Test]
        public void Reset_SameHierarchyPath_ProducesSameSeed()
        {
            var first = Agent("Guard");
            var second = Agent("Guard");
            first.ResetSeed();
            second.ResetSeed();

            Assert.That(first.Seed, Is.EqualTo(second.Seed));
        }

        private HtnAgentBehaviour Agent(string name, HtnWorldBehaviour world = null)
        {
            var gameObject = new GameObject(name);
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

        private HtnWorldBehaviour World()
        {
            var gameObject = new GameObject("World");
            _created.Add(gameObject);
            var world = gameObject.AddComponent<HtnWorldBehaviour>();
            TestFields.Set(world, "_usePlanningQueue", false);
            return world;
        }
    }
}
