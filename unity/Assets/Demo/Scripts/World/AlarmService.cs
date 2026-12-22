namespace HtnGraph.Demo.World
{
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>Alarm state of the level and its shared fact <c>alarm_raised</c>.</summary>
    public sealed class AlarmService : MonoBehaviour
    {
        /// <summary>Key of the shared fact.</summary>
        public const string FactKey = "alarm_raised";

        [SerializeField]
        private HtnWorldBehaviour _world;

        [SerializeField]
        private float _clearSeconds = 12f;

        private float _sinceLastSighting;

        /// <summary>Whether the alarm is raised.</summary>
        public bool IsRaised { get; private set; }

        /// <summary>Where the player was last seen.</summary>
        public Vector3 LastSeenPosition { get; private set; }

        /// <summary>Raises the alarm (or refreshes it) at a position.</summary>
        /// <param name="position">Where the player was seen.</param>
        public void Raise(Vector3 position)
        {
            LastSeenPosition = position;
            _sinceLastSighting = 0f;
            if (!IsRaised)
            {
                IsRaised = true;
                _world?.RaiseFact(FactKey, true);
            }
        }

        private void Update()
        {
            if (!IsRaised)
            {
                return;
            }

            _sinceLastSighting += Time.deltaTime;
            if (_sinceLastSighting >= _clearSeconds)
            {
                IsRaised = false;
                _world?.RaiseFact(FactKey, false);
            }
        }
    }
}
