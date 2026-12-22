namespace HtnGraph.Demo.Ui
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.InputSystem;

    /// <summary>
    /// Help card at the top left (what the scene shows and its controls), open at start; H toggles it. While it is
    /// closed, key prompts sit at the bottom right.
    /// </summary>
    public sealed class DemoHelpOverlay : MonoBehaviour
    {
        private static readonly (string Key, string Action)[] MoveKeys =
        {
            ("Click", "lock the mouse to look around (Esc frees it)"),
            ("WASD", "move"),
            ("Space", "jump"),
            ("Tab", "follow the next robot (Esc: back to first person)"),
        };

        private static readonly (string Key, string Action)[] DebugKeys =
        {
            ("F1", "robot panel and labels"),
            ("F2", "add or remove 12 robots"),
            ("F3", "drop the falling platforms"),
            ("F4", "low battery on the selected robot"),
            ("F5", "alarm where you stand"),
            ("F6", "empty the ground coins"),
            ("F7", "drop a platform during the next jump"),
        };

        [SerializeField]
        private string _title = "HTN Graph demo";

        [SerializeField]
        [TextArea(3, 12)]
        private string _summary = string.Empty;

        [SerializeField]
        private bool _debugKeys;

        private DemoUiSkin _skin;

        /// <summary>Whether the help card is shown.</summary>
        public bool Visible { get; set; } = true;

        /// <summary>Sets the texts; the builder calls it for each scene.</summary>
        /// <param name="title">Scene title.</param>
        /// <param name="summary">What the scene shows.</param>
        /// <param name="debugKeys">Whether the F1-F7 debug keys exist in this scene.</param>
        public void Configure(string title, string summary, bool debugKeys)
        {
            _title = title;
            _summary = summary;
            _debugKeys = debugKeys;
        }

        /// <summary>Every key the card lists, in order.</summary>
        /// <returns>Key and action pairs.</returns>
        public IReadOnlyList<(string Key, string Action)> Controls()
        {
            var controls = new List<(string Key, string Action)>(MoveKeys);
            if (_debugKeys)
            {
                controls.Add(("5 m", "walk up to a robot (or follow it) to open its panel"));
                controls.AddRange(DebugKeys);
            }

            controls.Add(("H", "show or hide this help"));
            return controls;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.hKey.wasPressedThisFrame)
            {
                Visible = !Visible;
            }
        }

        private void OnDestroy()
        {
            _skin?.Dispose();
        }

        private void OnGUI()
        {
            _skin ??= new DemoUiSkin();
            if (!Visible)
            {
                DrawPrompts();
                return;
            }

            GUILayout.BeginArea(new Rect(12f, 12f, 400f, Screen.height - 24f));
            GUILayout.BeginVertical(_skin.Panel);
            GUILayout.Label(_title, _skin.Title);
            if (!string.IsNullOrEmpty(_summary))
            {
                GUILayout.Label(_summary, _skin.Body);
            }

            var controls = Controls();
            _skin.Section("Controls");
            for (var i = 0; i < controls.Count; i++)
            {
                if (_debugKeys && controls[i].Key == "5 m")
                {
                    _skin.Section("Robot debugger");
                }

                _skin.Prompt(controls[i].Key, controls[i].Action);
            }

            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        private void DrawPrompts()
        {
            var prompts = _debugKeys ? new[] { ("H", "Help"), ("Tab", "Follow robot"), ("F1", "Panel") } : new[] { ("H", "Help"), ("Tab", "Follow robot") };
            var x = Screen.width - 12f;
            for (var i = prompts.Length - 1; i >= 0; i--)
            {
                var action = new GUIContent(prompts[i].Item2);
                var key = new GUIContent(prompts[i].Item1);
                var actionWidth = _skin.Body.CalcSize(action).x;
                var keyWidth = Mathf.Max(30f, _skin.Key.CalcSize(key).x);
                x -= actionWidth;
                GUI.Label(new Rect(x, Screen.height - 34f, actionWidth, 22f), action, _skin.Body);
                x -= keyWidth + 6f;
                GUI.Label(new Rect(x, Screen.height - 34f, keyWidth, 22f), key, _skin.Key);
                x -= 18f;
            }
        }
    }
}
