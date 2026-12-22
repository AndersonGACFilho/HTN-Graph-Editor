namespace HtnGraph.Demo.Ui
{
    using System.Linq;
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Demo.Player;
    using HtnGraph.Demo.Robots;
    using HtnGraph.Demo.World;
    using HtnGraph.Unity;
    using UnityEngine;
    using UnityEngine.InputSystem;

    /// <summary>
    /// Debug keys of the demo: F1 panel, F2 add or remove 12 robots, F3 drop the platforms, F4 low battery on the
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
                    battery.SetLevel(0.2f);
                }
            }

            if (keyboard.f5Key.wasPressedThisFrame && _alarm != null && _camera != null && _camera.Player != null)
            {
                _alarm.Raise(_camera.Player.position);
            }

            if (keyboard.f6Key.wasPressedThisFrame && _coins != null)
            {
                foreach (var coin in _coins.Coins.Where(c => c != null && c.transform.position.z <= RobotSensor.IslandStartZ))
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
                _trapTimer = 0.3f;
            }
        }

        private void ToggleExtraRobots()
        {
            var robots = FindObjectsByType<HtnAgentBehaviour>().OrderBy(r => r.name, System.StringComparer.Ordinal).ToList();
            if (robots.Count > 12)
            {
                foreach (var extra in robots.Skip(12))
                {
                    Destroy(extra.gameObject);
                }

                return;
            }

            var spawns = _spawns != null ? _spawns.GetComponentsInChildren<Transform>().Where(t => t != _spawns).ToList() : null;
            for (var i = 0; i < 12 && spawns != null && robots.Count > 0; i++)
            {
                var template = robots[i % robots.Count];
                var copy = Instantiate(template.gameObject, spawns[(12 + i) % spawns.Count].position, Quaternion.identity);
                copy.name = "Robot " + (13 + i).ToString("00");
            }
        }
    }
}
