namespace HtnGraph.Demo
{
    using System;
    using System.Linq;
    using HtnGraph.Execution;
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>World-space label above a robot: profile reason, chosen Method of the current route and last replan.</summary>
    public sealed class RobotStatusLabel : MonoBehaviour
    {
        [SerializeField]
        private TextMesh _text;

        private HtnAgentBehaviour _behaviour;
        private CourierBrain _brain;
        private HtnAgent _watched;
        private IDisposable _ticks;
        private string _lastReplan = "none";
        private string _policy = string.Empty;

        /// <summary>The label text.</summary>
        public string Text { get; private set; } = string.Empty;

        /// <summary>Sets the text mesh; the scene builder calls it.</summary>
        /// <param name="text">The label.</param>
        public void Configure(TextMesh text)
        {
            _text = text;
        }

        /// <summary>One line describing a replan record, also logged to the Console.</summary>
        /// <param name="record">The record.</param>
        /// <returns>For example "InfeasibleTask Partial reach_dropoff level 0, excluded reach_dropoff.via_door_a".</returns>
        public static string Describe(ReplanRecord record)
        {
            return record.Trigger + " " + record.Scope + " " + (record.TargetCompoundId ?? "roots") + " level " + record.LevelsClimbed
                + (record.ExcludedMethodIds.Count > 0 ? ", excluded " + string.Join(", ", record.ExcludedMethodIds) : string.Empty);
        }

        private void LateUpdate()
        {
            _behaviour = _behaviour != null ? _behaviour : GetComponent<HtnAgentBehaviour>();
            _brain = _brain != null ? _brain : GetComponent<CourierBrain>();
            var agent = _behaviour != null ? _behaviour.Agent : null;
            if (agent != _watched)
            {
                _ticks?.Dispose();
                _watched = agent;
                _ticks = agent?.Ticked.Subscribe(OnTicked);
            }

            var route = agent?.Plan.Decompositions.FirstOrDefault(d => d.CompoundTask.Id == "reach_dropoff")?.Method.Id ?? "-";
            Text = name + " (" + (_behaviour != null ? _behaviour.ReplanMode.ToString() : "?") + ")\n"
                + "profile: " + (_brain != null && _brain.Tracker != null ? _brain.Tracker.Reason : "-") + "\n"
                + "route: " + route + "\n"
                + "replan: " + _lastReplan + (_policy.Length > 0 ? "\npolicy: " + _policy : string.Empty);
            if (_text != null)
            {
                _text.text = Text;
                var camera = Camera.main;
                if (camera != null)
                {
                    _text.transform.rotation = Quaternion.LookRotation(_text.transform.position - camera.transform.position);
                }
            }
        }

        private void OnTicked(AgentTickResult tick)
        {
            if (tick.Replan != null && tick.Replan.Trigger != ReplanTrigger.NoPlan && tick.Replan.Trigger != ReplanTrigger.PlanCompleted)
            {
                _lastReplan = Describe(tick.Replan);
                Debug.Log("[HTN Demo] " + name + " replan: " + _lastReplan);
            }

            _policy = tick.PolicyOutcome != null ? tick.PolicyOutcome.Value.Reason : string.Empty;
        }

        private void OnDestroy()
        {
            _ticks?.Dispose();
        }
    }
}
