namespace HtnGraph.Demo
{
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Execution;
    using HtnGraph.Preferences;
    using HtnGraph.Unity;
    using UnityEngine;
    using UnityEngine.InputSystem;

    /// <summary>
    /// Scene control of the v0.2 scenes: D closes or opens door A, M toggles ReplanMode (restarting the couriers),
    /// F flickers the area-calm fact for one tick, B drops the cautious courier's battery to 20, I swaps the courier
    /// planning with the code domain for the one planning with the domain imported from HDDL ("Use imported domain"),
    /// and a slider sets the danger signal.
    /// </summary>
    public sealed class ScenarioControls : MonoBehaviour
    {
        [SerializeField]
        private CourierDoor _door;

        [SerializeField]
        private float _danger;

        [SerializeField]
        private GameObject _codeCourier;

        [SerializeField]
        private GameObject _importedCourier;

        [SerializeField]
        private bool _useImportedDomain;

        private int _flickerFrames;

        /// <summary>External signals the preference trackers read (danger).</summary>
        public ExternalSignals Signals { get; } = new ExternalSignals();

        /// <summary>Whether the courier with the imported domain is the active one.</summary>
        public bool UseImportedDomain => _useImportedDomain;

        /// <summary>Sets door A and the two couriers the I key swaps; the scene builder calls it.</summary>
        /// <param name="door">Door A, or null.</param>
        /// <param name="codeCourier">Courier planning with the code domain, or null.</param>
        /// <param name="importedCourier">Courier planning with the imported domain, or null.</param>
        public void Configure(CourierDoor door, GameObject codeCourier = null, GameObject importedCourier = null)
        {
            _door = door;
            _codeCourier = codeCourier;
            _importedCourier = importedCourier;
        }

        /// <summary>Activates the courier of the imported domain, or the one of the code domain.</summary>
        /// <param name="imported">Whether to use the imported domain.</param>
        public void UseImported(bool imported)
        {
            _useImportedDomain = imported;
            if (_codeCourier != null && _importedCourier != null)
            {
                _codeCourier.SetActive(!imported);
                _importedCourier.SetActive(imported);
            }
        }

        /// <summary>Sets the danger signal, from 0 to 1.</summary>
        /// <param name="value">The level.</param>
        public void SetDanger(float value)
        {
            _danger = Mathf.Clamp01(value);
            Signals.Set(CourierFacts.DangerSignal, _danger);
        }

        private void Start()
        {
            SetDanger(_danger);
            UseImported(_useImportedDomain);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.dKey.wasPressedThisFrame && _door != null)
            {
                _door.SetOpen(!_door.IsOpen);
            }

            if (keyboard != null && keyboard.iKey.wasPressedThisFrame && _importedCourier != null)
            {
                UseImported(!_useImportedDomain);
            }

            if (keyboard != null && keyboard.mKey.wasPressedThisFrame)
            {
                foreach (var courier in FindObjectsByType<CourierBrain>())
                {
                    var behaviour = courier.GetComponent<HtnAgentBehaviour>();
                    behaviour.ReplanMode = behaviour.ReplanMode == ReplanMode.Partial ? ReplanMode.Full : ReplanMode.Partial;
                    behaviour.Restart();
                }
            }

            if (keyboard != null && keyboard.bKey.wasPressedThisFrame)
            {
                foreach (var courier in FindObjectsByType<CourierBrain>())
                {
                    if (courier.Cautious && courier.TryGetComponent<Battery>(out var battery))
                    {
                        battery.SetLevel(0.2f);
                    }
                }
            }

            if (keyboard != null && keyboard.fKey.wasPressedThisFrame)
            {
                _flickerFrames = 2;
                SetCalm(false);
            }
            else if (_flickerFrames > 0 && --_flickerFrames == 0)
            {
                SetCalm(true);
            }
        }

        private void SetCalm(bool calm)
        {
            foreach (var world in FindObjectsByType<HtnWorldBehaviour>())
            {
                world.RaiseFact(CourierFacts.AreaCalm, calm);
            }
        }

        private void OnGUI()
        {
            var area = new Rect(Screen.width - 260f, Screen.height - 120f, 250f, 110f);
            GUI.Box(area, "Scenario");
            GUI.Label(new Rect(area.x + 10f, area.y + 22f, 230f, 20f), "Danger signal: " + _danger.ToString("0.00"));
            var value = GUI.HorizontalSlider(new Rect(area.x + 10f, area.y + 44f, 230f, 20f), _danger, 0f, 1f);
            if (!Mathf.Approximately(value, _danger))
            {
                SetDanger(value);
            }

            GUI.Label(new Rect(area.x + 10f, area.y + 62f, 230f, 44f), "D door A   M replan mode   F calm flicker\nB low battery" + (_importedCourier != null ? "   I imported domain" + (_useImportedDomain ? " (on)" : string.Empty) : string.Empty));
        }
    }
}
