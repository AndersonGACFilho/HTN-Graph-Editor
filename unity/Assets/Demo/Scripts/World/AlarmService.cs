namespace HtnGraph.Demo.World
{
    using HtnGraph.Demo.Robots;
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>Alarm state of the level and its shared fact <see cref="RobotFacts.AlarmRaised"/>.</summary>
    public sealed class AlarmService : MonoBehaviour
    {
        [SerializeField]
        private HtnWorldBehaviour _world;

        [SerializeField]
        private float _clearSeconds = 12f;

        private float _sinceLastSighting;

        /// <summary>Whether the alarm is raised.</summary>
        public bool IsRaised { get; private set; }

        /// <summary>Where the player was seen when the alarm went up; refreshes keep this point.</summary>
        public Vector3 LastSeenPosition { get; private set; }

        /// <summary>Number of times the alarm went up; robots remember the one they already checked.</summary>
        public int Sighting { get; private set; }

        /// <summary>Raises the alarm at a position, or only keeps it up when it is already raised.</summary>
        /// <param name="position">Where the player was seen.</param>
        public void Raise(Vector3 position)
        {
            _sinceLastSighting = 0f;
            if (!IsRaised)
            {
                LastSeenPosition = position;
                Sighting++;
                IsRaised = true;
                _world?.RaiseFact(RobotFacts.AlarmRaised, true);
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
                _world?.RaiseFact(RobotFacts.AlarmRaised, false);
            }
        }
    }
}
