namespace HtnGraph.Demo
{
    using System;
    using HtnGraph.Planning;
    using HtnGraph.Preferences;
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>After HtnAgentBehaviour.Agent exists, creates the robot's PreferenceTracker over its blackboard and points the strategy's preference at it.</summary>
    [RequireComponent(typeof(HtnAgentBehaviour))]
    public sealed class CourierBrain : MonoBehaviour
    {
        [SerializeField]
        private bool _cautious;

        [SerializeField]
        private ScenarioControls _controls;

        private HtnAgentBehaviour _behaviour;
        private HtnGraph.Execution.HtnAgent _wiredAgent;
        private IDisposable _refresh;

        /// <summary>The robot's preference tracker, or null before the agent exists.</summary>
        public PreferenceTracker Tracker { get; private set; }

        /// <summary>Whether this robot uses the cautious rules (else the aggressive profile).</summary>
        public bool Cautious => _cautious;

        /// <summary>Sets the profile and the scene controls; the scene builder calls it.</summary>
        /// <param name="cautious">Cautious rules or the aggressive profile.</param>
        /// <param name="controls">The scene controls that own the danger signal.</param>
        public void Configure(bool cautious, ScenarioControls controls)
        {
            _cautious = cautious;
            _controls = controls;
        }

        private void Update()
        {
            _behaviour = _behaviour != null ? _behaviour : GetComponent<HtnAgentBehaviour>();
            var agent = _behaviour.Agent;
            if (agent == null || agent == _wiredAgent)
            {
                return;
            }

            Unwire();
            _wiredAgent = agent;
            var signals = _controls != null ? _controls.Signals : new ExternalSignals();
            Tracker = new PreferenceTracker(_cautious ? CourierPreferences.Cautious() : CourierPreferences.Aggressive(), CourierObjectives.Create(), agent.Blackboard, signals);
            _refresh = agent.BlackboardChanged.Subscribe(_ => Tracker.Refresh());
            if (agent.Planner.Strategy is CostOrderedStrategy strategy && strategy.CostModel.Preference is SwitchablePreference preference)
            {
                preference.Use(Tracker);
            }
            else
            {
                Debug.LogError("[HTN] CourierBrain on '" + name + "' needs the CourierStrategyOption strategy.");
            }
        }

        private void OnDestroy()
        {
            Unwire();
        }

        private void Unwire()
        {
            _refresh?.Dispose();
            _refresh = null;
            Tracker?.Dispose();
            Tracker = null;
        }
    }
}
