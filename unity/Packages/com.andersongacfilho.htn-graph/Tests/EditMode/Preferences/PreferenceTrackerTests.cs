namespace HtnGraph.Tests.Preferences
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Conditions;
    using HtnGraph.Cost;
    using HtnGraph.Execution;
    using HtnGraph.Preferences;
    using HtnGraph.Tests.Execution;
    using HtnGraph.World;
    using NUnit.Framework;
    using static PreferenceTestData;

    /// <summary>Tests of the per-agent preference tracker.</summary>
    public class PreferenceTrackerTests
    {
        /// <summary>An invalid source is rejected before any evaluation of its rules.</summary>
        [Test]
        public void Constructor_InvalidSource_ThrowsArgumentException()
        {
            var source = new RulePreferenceSource("Guard", new[] { HurtRule("hurt", Profile("Typo", ("rsik", 1))) }, Balanced);

            Assert.Throws<ArgumentException>(() => new PreferenceTracker(source, Objectives, State(("health", 90)), new ExternalSignals()));
        }

        /// <summary>A blackboard change that matches a rule updates the weights on Refresh.</summary>
        [Test]
        public void Refresh_BlackboardChangesMatchingRule_UpdatesWeights()
        {
            var blackboard = State(("health", 90));
            var tracker = new PreferenceTracker(GuardSource(), Objectives, blackboard, new ExternalSignals());
            blackboard.Set("health", 10);
            tracker.Refresh();

            Assert.That(tracker.Weights, Is.EqualTo(Cautious.Resolve(Objectives)));
        }

        /// <summary>A change of weights raises PreferenceChanged once.</summary>
        [Test]
        public void Refresh_WeightsChange_RaisesPreferenceChangedOnce()
        {
            var blackboard = State(("health", 90));
            var tracker = new PreferenceTracker(GuardSource(), Objectives, blackboard, new ExternalSignals());
            var changes = new List<PreferenceChange>();
            tracker.PreferenceChanged.Subscribe(changes.Add);
            blackboard.Set("health", 10);
            tracker.Refresh();

            Assert.That(changes, Has.Count.EqualTo(1));
        }

        /// <summary>Equal weights raise nothing.</summary>
        [Test]
        public void Refresh_WeightsUnchanged_DoesNotRaisePreferenceChanged()
        {
            var tracker = new PreferenceTracker(GuardSource(), Objectives, State(("health", 90)), new ExternalSignals());
            var changes = 0;
            tracker.PreferenceChanged.Subscribe(_ => changes++);
            tracker.Refresh();

            Assert.That(changes, Is.Zero);
        }

        /// <summary>Setting a signal re-evaluates the tracker.</summary>
        [Test]
        public void SignalsSet_ChangesMatchingRule_UpdatesWeights()
        {
            var signals = new ExternalSignals();
            var source = new RulePreferenceSource("Difficulty", new[]
            {
                new PreferenceRule("hard", null, new[] { new SignalCondition("difficulty", ConditionOperator.Greater, 2) }, Aggressive),
            }, Balanced);
            var tracker = new PreferenceTracker(source, Objectives, State(), signals);
            signals.Set("difficulty", 3);

            Assert.That(tracker.Weights, Is.EqualTo(Aggressive.Resolve(Objectives)));
        }

        /// <summary>A new source changes what an existing cost model reads.</summary>
        [Test]
        public void SetSource_NewSource_CostModelReadsNewWeights()
        {
            var tracker = new PreferenceTracker(new FixedProfileSource(Cautious), Objectives, State(), new ExternalSignals());
            var model = new CostModel(Objectives, new WeightedSumScalarizer(), tracker);
            tracker.SetSource(new FixedProfileSource(Aggressive));

            Assert.That(model.CurrentWeights, Is.EqualTo(Aggressive.Resolve(Objectives)));
        }

        /// <summary>After Dispose, signals no longer re-evaluate the tracker.</summary>
        [Test]
        public void Dispose_ThenSignalSet_DoesNotReevaluate()
        {
            var signals = new ExternalSignals();
            var source = new RulePreferenceSource("Difficulty", new[]
            {
                new PreferenceRule("hard", null, new[] { new SignalCondition("difficulty", ConditionOperator.Greater, 2) }, Aggressive),
            }, Balanced);
            var tracker = new PreferenceTracker(source, Objectives, State(), signals);
            tracker.Dispose();
            signals.Set("difficulty", 3);

            Assert.That(tracker.Weights, Is.EqualTo(Balanced.Resolve(Objectives)));
        }

        /// <summary>A preference change leaves the agent's plan alone.</summary>
        [Test]
        public void Refresh_WeightsChange_DoesNotTouchAgentPlan()
        {
            var kit = new AgentTestKit();
            kit.Blackboard.Set("health", 90);
            kit.Script("walk", TaskStatus.Running);
            var agent = kit.Agent(AgentTestKit.Patrol());
            agent.Tick();
            var plan = agent.Plan;
            var tracker = new PreferenceTracker(GuardSource(), Objectives, kit.Blackboard, new ExternalSignals());
            kit.Blackboard.Set("health", 10);
            tracker.Refresh();

            Assert.That(agent.Plan, Is.SameAs(plan));
        }

        private static RulePreferenceSource GuardSource()
        {
            return new RulePreferenceSource("Guard", new[] { HurtRule("hurt", Cautious) }, Balanced);
        }
    }
}
