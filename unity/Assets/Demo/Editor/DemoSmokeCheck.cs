namespace HtnGraph.Demo.Editor
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using HtnGraph.Demo.Robots;
    using HtnGraph.Unity;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;

    /// <summary>
    /// Plays DemoPatrol for a few seconds: checks that the six robots plan and walk, then adds robots up
    /// to 24 and measures frames per second. Menu HTN Demo/Run Smoke Check, or
    /// -executeMethod HtnGraph.Demo.Editor.DemoSmokeCheck.Run (without -quit; it exits by itself in batch mode).
    /// </summary>
    [InitializeOnLoad]
    public static class DemoSmokeCheck
    {
        private const string ActiveKey = "HtnDemoSmokeCheck";
        private const string ScenarioKey = "HtnDemoSmokeScenario";
        private const float PatrolSeconds = 8f;
        private const float StressSeconds = 8f;
        private const int StressRobots = 24;

        private static readonly Dictionary<HtnAgentBehaviour, Vector3> Starts = new Dictionary<HtnAgentBehaviour, Vector3>();
        private static double _phaseStart = -1;
        private static int _phase;
        private static int _frames;

        static DemoSmokeCheck()
        {
            if (SessionState.GetBool(ActiveKey, false))
            {
                EditorApplication.update += Step;
            }
        }

        /// <summary>Opens DemoPatrol and enters Play Mode with the check running.</summary>
        [MenuItem("HTN Demo/Run Smoke Check")]
        public static void Run()
        {
            Start("DemoPatrol", false);
        }

        /// <summary>Plays DemoV01 for 20 s and logs every robot's mode, current task, replans and stop reason.</summary>
        [MenuItem("HTN Demo/Run Scenario Check")]
        public static void RunScenario()
        {
            Start("DemoV01", true);
        }

        private static void Start(string scene, bool scenario)
        {
            EditorSceneManager.OpenScene("Assets/Demo/Scenes/" + scene + ".unity");
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ScenarioKey, scenario);
            EditorApplication.update -= Step;
            EditorApplication.update += Step;
            EditorApplication.EnterPlaymode();
        }

        private static void Step()
        {
            if (!EditorApplication.isPlaying)
            {
                return;
            }

            var now = EditorApplication.timeSinceStartup;
            if (_phaseStart < 0)
            {
                _phaseStart = now;
                foreach (var robot in Object.FindObjectsByType<HtnAgentBehaviour>())
                {
                    Starts[robot] = robot.transform.position;
                }

                return;
            }

            _frames++;
            if (SessionState.GetBool(ScenarioKey, false))
            {
                if (now - _phaseStart >= 20f)
                {
                    var lines = Object.FindObjectsByType<HtnGraph.Demo.Ui.RobotDebugRecorder>().OrderBy(r => r.name).Select(r =>
                        r.name + " [" + r.Mode + "] roots " + string.Join(",", r.Agent?.RootTasks.Select(t => t.Id) ?? new string[0])
                        + " task " + (r.Agent?.Plan.Current?.Id ?? "-") + " stop " + (r.Agent?.StopReason?.ToString() ?? "-")
                        + " plans " + r.Cost.PlansBuilt + " | " + string.Join(" ; ", r.History.Take(3)));
                    Debug.Log("[HTN Demo smoke] scenario after 20 s:\n" + string.Join("\n", lines));
                    Finish();
                }

                return;
            }

            if (_phase == 0 && now - _phaseStart >= PatrolSeconds)
            {
                var report = Starts.Keys.OrderBy(r => r.name).Select(r => r.name + ": ticks " + (r.Agent?.TickCount ?? 0)
                    + ", moved " + Vector3.Distance(Starts[r], r.transform.position).ToString("0.0", CultureInfo.InvariantCulture) + " m").ToList();
                Debug.Log("[HTN Demo smoke] patrol after " + PatrolSeconds.ToString(CultureInfo.InvariantCulture) + " s:\n" + string.Join("\n", report));
                AddRobots(StressRobots);
                _phase = 1;
                _phaseStart = now;
                _frames = 0;
            }
            else if (_phase == 1 && now - _phaseStart >= StressSeconds)
            {
                var robots = Object.FindObjectsByType<HtnAgentBehaviour>();
                var walking = robots.Count(r => r.Agent != null && r.Agent.TickCount > 0);
                Debug.Log("[HTN Demo smoke] " + robots.Length + " robots (" + walking + " ticking): "
                    + (_frames / (now - _phaseStart)).ToString("0", CultureInfo.InvariantCulture) + " frames per second over "
                    + StressSeconds.ToString(CultureInfo.InvariantCulture) + " s");
                Finish();
            }
        }

        private static void AddRobots(int total)
        {
            var template = Object.FindObjectsByType<HtnAgentBehaviour>().OrderBy(r => r.name).First();
            var spawns = GameObject.Find("Markers").GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("RobotSpawn")).OrderBy(t => t.name).ToList();
            for (var i = Object.FindObjectsByType<HtnAgentBehaviour>().Length; i < total && i < spawns.Count; i++)
            {
                var copy = Object.Instantiate(template.gameObject, spawns[i].position, Quaternion.identity);
                copy.name = "Robot " + (i + 1).ToString("00");
                var services = template.GetComponent<RobotServices>();
                var shift = services.Waypoints.Count > 0 ? i % services.Waypoints.Count : 0;
                copy.GetComponent<RobotServices>().Assign(services.Coins, services.Enemies, services.Station, services.Waypoints.Skip(shift).Concat(services.Waypoints.Take(shift)));
            }
        }

        private static void Finish()
        {
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.update -= Step;
            EditorApplication.ExitPlaymode();
            if (Application.isBatchMode)
            {
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
            }
        }
    }
}
