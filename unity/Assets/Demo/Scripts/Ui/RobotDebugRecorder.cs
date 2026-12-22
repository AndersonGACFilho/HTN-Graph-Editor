namespace HtnGraph.Demo.Ui
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Demo.BehaviorTree;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>Keeps what the debug panel shows for one robot, fed by its agent's and planner's events.</summary>
    public sealed class RobotDebugRecorder : MonoBehaviour
    {
        /// <summary>Replans kept in the history.</summary>
        public const int HistorySize = 8;

        private readonly List<string> _history = new List<string>();
        private readonly PlanningCostRecorder _cost = new PlanningCostRecorder();
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private HtnAgentBehaviour _behaviour;

        /// <summary>The robot's agent, once created.</summary>
        public HtnAgent Agent => _behaviour != null ? _behaviour.Agent : null;

        /// <summary>"A · live" or "B · Behavior Tree".</summary>
        public string Mode { get; private set; } = string.Empty;

        /// <summary>Result of the last tick, or null.</summary>
        public AgentTickResult LastTick { get; private set; }

        /// <summary>Last replans, newest first.</summary>
        public IReadOnlyList<string> History => _history;

        /// <summary>Planning cost of the agent so far.</summary>
        public PlanningCost Cost => _cost.Snapshot();

        private void Start()
        {
            _behaviour = GetComponent<HtnAgentBehaviour>();
            Mode = GetComponent<RobotBrain>() != null ? "B · Behavior Tree" : "A · live";
        }

        private void Update()
        {
            if (_subscriptions.Count > 0 || Agent == null)
            {
                return;
            }

            _subscriptions.Add(_cost.Attach(Agent.Planner));
            _subscriptions.Add(Agent.Ticked.Subscribe(result => LastTick = result));
            _subscriptions.Add(Agent.PlanChanged.Subscribe(Record));
        }

        private void Record(PlanChange change)
        {
            var violation = change.Violation;
            var line = "t" + change.TickIndex + " " + change.Trigger + " (" + (change.Replan?.Scope.ToString() ?? "Full") + ")"
                + (violation != null ? ": " + violation.Kind + " " + (violation.Method?.Id ?? violation.Task?.Id) + " [" + string.Join(", ", violation.FailedConditionKeys) + "]" : string.Empty)
                + " → " + change.NewPlan.Tasks.Count + " tasks";
            _history.Insert(0, line);
            if (_history.Count > HistorySize)
            {
                _history.RemoveAt(_history.Count - 1);
            }
        }

        private void OnDestroy()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }
        }
    }
}
