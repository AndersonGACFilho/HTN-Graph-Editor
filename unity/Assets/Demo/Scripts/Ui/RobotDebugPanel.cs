namespace HtnGraph.Demo.Ui
{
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
        private GUIStyle _label;
        private GUIStyle _text;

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

        private void OnGUI()
        {
            if (!Visible)
            {
                return;
            }

            _label ??= new GUIStyle(GUI.skin.box) { fontSize = 11, alignment = TextAnchor.MiddleCenter };
            _text ??= new GUIStyle(GUI.skin.label) { fontSize = 12, richText = true, wordWrap = true };
            var camera = Camera.main;
            foreach (var robot in _robots)
            {
                if (robot == null || robot.Agent == null || camera == null)
                {
                    continue;
                }

                var screen = camera.WorldToScreenPoint(robot.transform.position + (Vector3.up * _labelHeight));
                if (screen.z > 0f)
                {
                    var text = robot.Agent.IsStopped ? "stopped: " + robot.Agent.StopReason : robot.Agent.Plan.Current?.Id ?? "planning";
                    var size = _label.CalcSize(new GUIContent(text));
                    GUI.Box(new Rect(screen.x - (size.x / 2f), Screen.height - screen.y, size.x + 6f, 20f), text, _label);
                }
            }

            if (Selected != null && Selected.Agent != null)
            {
                var area = new Rect(Screen.width - 430f, 10f, 420f, Screen.height - 20f);
                GUILayout.BeginArea(area, GUI.skin.box);
                _scroll = GUILayout.BeginScrollView(_scroll);
                GUILayout.Label(Describe(Selected), _text);
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }
        }

        private string Describe(RobotDebugRecorder robot)
        {
            var agent = robot.Agent;
            var text = new StringBuilder();
            text.Append("<b><size=15>").Append(robot.name).Append("</size></b>  ").Append(robot.Mode).Append('\n');
            text.Append("Roots: ").Append(string.Join(", ", agent.RootTasks.Select(t => t.Id)));
            if (agent.IsStopped)
            {
                text.Append("   <color=#ff8080>stopped: ").Append(agent.StopReason).Append("</color>");
            }

            var tick = robot.LastTick;
            text.Append("\n\n<b>Current task</b>\n").Append(agent.Plan.Current?.Id ?? "—")
                .Append("   ").Append(tick?.Status?.ToString() ?? string.Empty).Append("   tick ").Append(agent.TickCount).Append('\n');
            if (tick?.PolicyOutcome != null)
            {
                text.Append("Policy: ").Append(tick.PolicyOutcome.Value.Decision).Append(" (").Append(tick.PolicyOutcome.Value.Reason).Append(")\n");
            }

            text.Append("\n<b>Plan</b>\n");
            for (var i = 0; i < agent.Plan.Tasks.Count; i++)
            {
                var marker = i < agent.Plan.ExecutedCount ? "<color=#808080>✓ " : i == agent.Plan.ExecutedCount ? "<color=#80ff80>▶ " : "· ";
                text.Append(marker).Append(agent.Plan.Tasks[i].Id).Append(i <= agent.Plan.ExecutedCount ? "</color>" : string.Empty).Append('\n');
            }

            text.Append("\n<b>Method choices</b>\n");
            foreach (var record in agent.Plan.Decompositions.OrderBy(d => d.StartIndex).ThenBy(d => d.Depth))
            {
                text.Append(new string(' ', record.Depth * 2)).Append(record.CompoundTask.Id).Append(" → <b>").Append(record.Method.Id)
                    .Append("</b> [").Append(record.StartIndex).Append(',').Append(record.EndIndex).Append(")\n");
                foreach (var method in record.CompoundTask.Methods.Where(m => m != record.Method))
                {
                    var unmet = ConstraintEvaluation.FindUnsatisfiedKeys(method.Preconditions.Concat(method.Invariants).ToList(), agent.Blackboard);
                    text.Append(new string(' ', (record.Depth * 2) + 2)).Append(record.Failed.Contains(method) ? "✗ tried " : "· ")
                        .Append(method.Id).Append(unmet.Count > 0 ? "  <color=#ffb060>needs " + string.Join(", ", unmet) + "</color>" : "  (feasible now)").Append('\n');
                }
            }

            text.Append("\n<b>Blackboard</b>\n");
            foreach (var fact in agent.Blackboard.GetEntries().OrderBy(e => e.Key, System.StringComparer.Ordinal))
            {
                text.Append(fact.Key).Append(" = ").Append(fact.Value).Append('\n');
            }

            text.Append("\n<b>Replan history</b>\n");
            foreach (var line in robot.History)
            {
                text.Append(line).Append('\n');
            }

            var cost = robot.Cost;
            text.Append("\n<b>Planning cost</b>\n").Append(cost.PlansBuilt).Append(" plans, ").Append(cost.Backtracks).Append(" backtracks, depth ")
                .Append(cost.MaxDepth).Append(", ").Append(cost.Decisions).Append(" decisions, ")
                .Append(cost.TotalDuration.TotalMilliseconds.ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms total\n");
            if (_world != null && _world.PlanningQueue != null)
            {
                text.Append("\n<b>World</b>\nPlanning queue: ").Append(_world.PlanningQueue.PendingCount).Append(" waiting\n");
            }

            return text.ToString();
        }
    }
}
