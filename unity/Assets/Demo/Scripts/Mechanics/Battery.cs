namespace HtnGraph.Demo.Mechanics
{
    using UnityEngine;
    using UnityEngine.AI;

    /// <summary>Battery of a robot: drains while moving and recharges at a station.</summary>
    public sealed class Battery : MonoBehaviour
    {
        [SerializeField]
        [Range(0f, 1f)]
        private float _level = 1f;

        [SerializeField]
        private float _movingDrainPerSecond = 0.02f;

        [SerializeField]
        private float _idleDrainPerSecond = 0.005f;

        [SerializeField]
        private float _movingSpeedThreshold = 0.1f;

        [SerializeField]
        private float _lowThreshold = 0.25f;

        private NavMeshAgent _agent;

        /// <summary>Charge in [0, 1].</summary>
        public float Level => _level;

        /// <summary>Level at or below 0.25.</summary>
        public bool IsLow => _level <= _lowThreshold + 1e-5f;

        /// <summary>Level at 1.</summary>
        public bool IsFull => _level >= 1f;

        /// <summary>Adds charge, clamped to 1.</summary>
        /// <param name="amount">Charge to add.</param>
        public void Charge(float amount)
        {
            _level = Mathf.Clamp01(_level + Mathf.Max(0f, amount));
        }

        /// <summary>Sets the level directly (debug key F4).</summary>
        /// <param name="level">New level, clamped to [0, 1].</param>
        public void SetLevel(float level)
        {
            _level = Mathf.Clamp01(level);
        }

        /// <summary>Removes the charge used over <paramref name="seconds"/> at the given speed; called every frame.</summary>
        /// <param name="seconds">Elapsed time.</param>
        /// <param name="speed">Current speed in m/s.</param>
        public void Drain(float seconds, float speed)
        {
            var rate = speed > _movingSpeedThreshold ? _movingDrainPerSecond : _idleDrainPerSecond;
            _level = Mathf.Clamp01(_level - (rate * Mathf.Max(0f, seconds)));
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
        }

        private void Update()
        {
            Drain(Time.deltaTime, _agent != null ? _agent.velocity.magnitude : 0f);
        }
    }
}
