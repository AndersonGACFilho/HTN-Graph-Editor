namespace HtnGraph.Demo.Ui
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using HtnGraph.Conditions;
    using HtnGraph.Demo.Player;
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>
    /// Real-time debugger of the demo: a label with the current task above every robot, and a side panel for the
    /// robot the camera follows or the nearest robot within reach of the player (current task, plan, method choices,
    /// blackboard, replan history, planning cost). F1 toggles it.
    /// </summary>
    public sealed class RobotDebugPanel : MonoBehaviour
    {
        [SerializeField]
        private FollowCamera _camera;

        [SerializeField]
        private HtnWorldBehaviour _world;

        [SerializeField]
        private float _reach = 5f;

        [SerializeField]
        private float _labelHeight = 1.7f;

        [SerializeField]
        private float _robotListRefreshSeconds = 0.5f;

        private RobotDebugRecorder[] _robots = new RobotDebugRecorder[0];
        private float _robotListAge;
        private Vector2 _scroll;
        private DemoUiSkin _skin;

        /// <summary>Whether labels and the panel are drawn.</summary>
        public bool Visible { get; set; } = true;

        /// <summary>The robot whose panel is open, or null.</summary>
        public RobotDebugRecorder Selected { get; private set; }

        private void Update()
        {
            _robotListAge += Time.deltaTime;
            if (_robotListAge >= _robotListRefreshSeconds || _robots.Length == 0)
            {
                _robotListAge = 0f;
                _robots = FindObjectsByType<RobotDebugRecorder>();
            }

            var followed = _camera != null && _camera.Followed != null ? _camera.Followed.GetComponent<RobotDebugRecorder>() : null;
            Selected = followed != null ? followed : Nearest();
        }

        private RobotDebugRecorder Nearest()
        {
            if (_camera == null || _camera.Player == null)
            {
                return null;
            }

            return _robots.Where(r => r != null && Vector3.Distance(r.transform.position, _camera.Player.position) <= _reach)
                .OrderBy(r => Vector3.Distance(r.transform.position, _camera.Player.position)).FirstOrDefault();
        }

        private void OnDestroy()
        {
            _skin?.Dispose();
        }

        private void OnGUI()
        {
            if (!Visible)
            {
                return;
            }

            _skin ??= new DemoUiSkin();
            var camera = Camera.main;
            foreach (var robot in _robots)
            {
                if (robot == null || robot.Agent == null || camera == null)
                {
                    continue;
                }

                var screen = camera.WorldToScreenPoint(robot.transform.position + (Vector3.up * _labelHeight));
                if (screen.z > 0f && screen.z < 40f)
                {
                    var task = robot.Agent.IsStopped ? DemoUiSkin.Paint(DemoUiSkin.Orange, "stopped: " + robot.Agent.StopReason) : robot.Agent.Plan.Current?.Id ?? "planning";
                    var content = new GUIContent((robot.Mode.Length > 0 ? DemoUiSkin.Paint(DemoUiSkin.Dim, robot.Mode.Substring(0, 1)) + "  " : string.Empty) + task);
                    var size = _skin.Tag.CalcSize(content);
                    GUI.Label(new Rect(screen.x - (size.x / 2f), Screen.height - screen.y, size.x, 20f), content, _skin.Tag);
                }
            }

            if (Selected == null || Selected.Agent == null)
            {
                return;
            }

            GUI.depth = 0;
            var width = Mathf.Min(420f, Screen.width * 0.45f);
            GUILayout.BeginArea(new Rect(Screen.width - width - 12f, 12f, width, Screen.height - 60f));
            GUILayout.BeginVertical(_skin.Panel);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Selected.name, _skin.Title);
            GUILayout.FlexibleSpace();
            GUILayout.Label(Selected.Mode, _skin.Tag);
            GUILayout.EndHorizontal();
            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (var (title, body) in Describe(Selected))
            {
                _skin.Section(title);
                GUILayout.Label(body, _skin.Body);
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        private List<(string Title, string Body)> Describe(RobotDebugRecorder robot)
        {
            var agent = robot.Agent;
            var sections = new List<(string Title, string Body)>();
            var text = new StringBuilder();
            var tick = robot.LastTick;
            text.Append(DemoUiSkin.Paint(DemoUiSkin.Yellow, "<b>" + (agent.Plan.Current?.Id ?? "—") + "</b>"))
                .Append("   ").Append(tick?.Status?.ToString() ?? string.Empty).Append("   tick ").Append(agent.TickCount).Append('\n');
            text.Append("Roots: ").Append(string.Join(", ", agent.RootTasks.Select(t => t.Id)));
            if (agent.IsStopped)
            {
                text.Append('\n').Append(DemoUiSkin.Paint(DemoUiSkin.Orange, "stopped: " + agent.StopReason));
            }

            if (tick?.PolicyOutcome != null)
            {
                text.Append("\nPolicy: ").Append(tick.PolicyOutcome.Value.Decision).Append(" (").Append(tick.PolicyOutcome.Value.Reason).Append(')');
            }

            sections.Add(("Current task", text.ToString()));

            text.Clear();
            for (var i = 0; i < agent.Plan.Tasks.Count; i++)
            {
                var id = agent.Plan.Tasks[i].Id;
                text.Append(i < agent.Plan.ExecutedCount ? DemoUiSkin.Paint(DemoUiSkin.Dim, "✓ " + id)
                    : i == agent.Plan.ExecutedCount ? DemoUiSkin.Paint(DemoUiSkin.Yellow, "▶ <b>" + id + "</b>") : "· " + id).Append('\n');
            }

            sections.Add(("Plan", text.Length > 0 ? text.ToString().TrimEnd() : DemoUiSkin.Paint(DemoUiSkin.Dim, "empty")));

            text.Clear();
            foreach (var record in agent.Plan.Decompositions.OrderBy(d => d.StartIndex).ThenBy(d => d.Depth))
            {
                text.Append(new string(' ', record.Depth * 2)).Append(record.CompoundTask.Id).Append(" → ")
                    .Append(DemoUiSkin.Paint(DemoUiSkin.Yellow, "<b>" + record.Method.Id + "</b>"))
                    .Append(DemoUiSkin.Paint(DemoUiSkin.Dim, " [" + record.StartIndex + "," + record.EndIndex + ")")).Append('\n');
                foreach (var method in record.CompoundTask.Methods.Where(m => m != record.Method))
                {
                    var unmet = ConstraintEvaluation.FindUnsatisfiedKeys(method.Preconditions.Concat(method.Invariants).ToList(), agent.Blackboard);
                    text.Append(new string(' ', (record.Depth * 2) + 2)).Append(record.Failed.Contains(method) ? DemoUiSkin.Paint(DemoUiSkin.Orange, "✗ tried ") : "· ")
                        .Append(method.Id).Append(unmet.Count > 0 ? "  " + DemoUiSkin.Paint(DemoUiSkin.Orange, "needs " + string.Join(", ", unmet)) : "  " + DemoUiSkin.Paint(DemoUiSkin.Green, "feasible now"))
                        .Append('\n');
                }
            }

            sections.Add(("Method choices", text.ToString().TrimEnd()));

            text.Clear();
            foreach (var fact in agent.Blackboard.GetEntries().OrderBy(e => e.Key, System.StringComparer.Ordinal))
            {
                text.Append(DemoUiSkin.Paint(DemoUiSkin.Dim, fact.Key)).Append("  ").Append(fact.Value).Append('\n');
            }

            sections.Add(("Blackboard", text.ToString().TrimEnd()));
            sections.Add(("Replan history", robot.History.Count > 0 ? string.Join("\n", robot.History) : DemoUiSkin.Paint(DemoUiSkin.Dim, "no replans yet")));

            var cost = robot.Cost;
            text.Clear();
            text.Append(cost.PlansBuilt).Append(" plans, ").Append(cost.Backtracks).Append(" backtracks, depth ")
                .Append(cost.MaxDepth).Append(", ").Append(cost.Decisions).Append(" decisions, ")
                .Append(cost.TotalDuration.TotalMilliseconds.ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms total");
            if (_world != null && _world.PlanningQueue != null)
            {
                text.Append("\nPlanning queue: ").Append(_world.PlanningQueue.PendingCount).Append(" waiting");
            }

            sections.Add(("Planning cost", text.ToString()));
            return sections;
        }
    }
}
