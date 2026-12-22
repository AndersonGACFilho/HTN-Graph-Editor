namespace HtnGraph.Demo.Ui
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Demo.Player;
    using HtnGraph.Demo.Robots;
    using HtnGraph.Demo.World;
    using HtnGraph.Unity;
    using UnityEngine;
    using UnityEngine.InputSystem;

    /// <summary>
    /// Debug keys of the demo: F1 panel, F2 add or remove extra robots, F3 drop the platforms, F4 low battery on the
    /// followed or nearest robot, F5 alarm at the player, F6 island wave, F7 jump trap.
    /// </summary>
    public sealed class DemoDebugControls : MonoBehaviour
    {
        [SerializeField]
        private RobotDebugPanel _panel;

        [SerializeField]
        private FollowCamera _camera;

        [SerializeField]
        private CoinField _coins;

        [SerializeField]
        private AlarmService _alarm;

        [SerializeField]
        private Transform _spawns;

        [SerializeField]
        private IslandArea _island;

        [SerializeField]
        private int _extraRobots = 12;

        [SerializeField]
        private float _lowBatteryLevel = 0.2f;

        [SerializeField]
        private float _trapDelaySeconds = 0.3f;

        private readonly List<GameObject> _extras = new List<GameObject>();
        private bool _trapArmed;
        private JumpLink _trapLink;
        private float _trapTimer;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.f1Key.wasPressedThisFrame && _panel != null)
            {
                _panel.Visible = !_panel.Visible;
            }

            if (keyboard.f2Key.wasPressedThisFrame)
            {
                ToggleExtraRobots();
            }

            if (keyboard.f3Key.wasPressedThisFrame)
            {
                foreach (var platform in FindObjectsByType<FallingPlatform>())
                {
                    platform.Destabilize();
                }
            }

            if (keyboard.f4Key.wasPressedThisFrame && _panel != null && _panel.Selected != null)
            {
                if (_panel.Selected.TryGetComponent<Battery>(out var battery))
                {
                    battery.SetLevel(_lowBatteryLevel);
                }
            }

            if (keyboard.f5Key.wasPressedThisFrame && _alarm != null && _camera != null && _camera.Player != null)
            {
                _alarm.Raise(_camera.Player.position);
            }

            if (keyboard.f6Key.wasPressedThisFrame && _coins != null && _island != null)
            {
                foreach (var coin in _coins.Coins.Where(c => c != null && !_island.Contains(c.transform.position)))
                {
                    coin.TryCollect(coin.gameObject);
                }
            }

            if (keyboard.f7Key.wasPressedThisFrame)
            {
                _trapArmed = true;
            }

            RunTrap();
        }

        private void RunTrap()
        {
            if (_trapLink != null)
            {
                _trapTimer -= Time.deltaTime;
                if (_trapTimer <= 0f)
                {
                    _trapLink.Platforms.LastOrDefault()?.Destabilize();
                    _trapLink = null;
                }

                return;
            }

            if (!_trapArmed)
            {
                return;
            }

            var jumper = FindObjectsByType<RobotJumper>().FirstOrDefault(j => j.State == JumpState.Jumping && j.CurrentLink != null);
            if (jumper != null)
            {
                _trapArmed = false;
                _trapLink = jumper.CurrentLink;
                _trapTimer = _trapDelaySeconds;
            }
        }

        private void ToggleExtraRobots()
        {
            _extras.RemoveAll(extra => extra == null);
            if (_extras.Count > 0)
            {
                foreach (var extra in _extras)
                {
                    Destroy(extra);
                }

                _extras.Clear();
                return;
            }

            var robots = FindObjectsByType<HtnAgentBehaviour>().OrderBy(r => r.name, System.StringComparer.Ordinal).ToList();
            var spawns = _spawns != null ? _spawns.GetComponentsInChildren<Transform>().Where(t => t != _spawns).ToList() : new List<Transform>();
            if (robots.Count == 0 || spawns.Count == 0)
            {
                return;
            }

            for (var i = 0; i < _extraRobots; i++)
            {
                var number = robots.Count + i;
                var copy = Instantiate(robots[i % robots.Count].gameObject, spawns[number % spawns.Count].position, Quaternion.identity);
                copy.name = "Robot " + (number + 1).ToString("00", CultureInfo.InvariantCulture);
                _extras.Add(copy);
            }
        }
    }
}
