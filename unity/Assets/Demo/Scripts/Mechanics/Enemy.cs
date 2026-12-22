namespace HtnGraph.Demo.Mechanics
{
    using System.Collections.Generic;
    using HtnGraph.Unity;
    using UnityEngine;
    using UnityEngine.AI;

    /// <summary>
    /// Enemy patrolling waypoints on the NavMesh. It chases the player or a robot that comes within its sight radius
    /// and gives up when the prey gets past the lose radius, after the chase time, when it strays past the leash from
    /// its patrol, or after a catch; then it ignores that prey for a while and returns to its patrol.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class Enemy : MonoBehaviour
    {
        [SerializeField]
        private List<Transform> _waypoints = new List<Transform>();

        [SerializeField]
        private Transform _player;

        [SerializeField]
        private float _threatRadius = 6f;

        [SerializeField]
        private float _speed = 2f;

        [SerializeField]
        private float _chaseSpeed = 3.2f;

        [SerializeField]
        private float _sightRadius = 7f;

        [SerializeField]
        private float _loseRadius = 12f;

        [SerializeField]
        private float _catchRadius = 1.1f;

        [SerializeField]
        private float _restSeconds = 4f;

        [SerializeField]
        private float _scanSeconds = 0.25f;

        [SerializeField]
        private float _maxChaseSeconds = 6f;

        [SerializeField]
        private float _leashRadius = 14f;

        [SerializeField]
        private float _ignoreSeconds = 10f;

        [SerializeField]
        private float _waypointReachDistance = 0.5f;

        private readonly List<Transform> _robots = new List<Transform>();
        private readonly Dictionary<Transform, float> _ignoredUntil = new Dictionary<Transform, float>();
        private NavMeshAgent _agent;
        private Transform _prey;
        private int _next;
        private float _rest;
        private float _scanTimer;
        private float _chaseTime;

        /// <summary>Distance under which robots consider the enemy near.</summary>
        public float ThreatRadius => _threatRadius;

        /// <summary>Patrol waypoints in loop order.</summary>
        public List<Transform> Waypoints => _waypoints;

        /// <summary>What the enemy chases now, or null while it patrols.</summary>
        public Transform Prey => _prey;

        /// <summary>The player, chased like any robot.</summary>
        public Transform Player
        {
            get => _player;
            set => _player = value;
        }

        private void Start()
        {
            _agent = GetComponent<NavMeshAgent>();
            _agent.speed = _speed;
            MoveToNext();
        }

        private void Update()
        {
            if (_agent == null || !_agent.isOnNavMesh)
            {
                return;
            }

            _rest -= Time.deltaTime;
            _scanTimer -= Time.deltaTime;
            if (_scanTimer <= 0f)
            {
                _scanTimer = _scanSeconds;
                UpdatePrey();
            }

            if (_prey != null)
            {
                _chaseTime += Time.deltaTime;
                if (Vector3.Distance(transform.position, _prey.position) <= _catchRadius)
                {
                    StopChase(_restSeconds);
                }

                return;
            }

            if (!_agent.pathPending && _agent.remainingDistance < _waypointReachDistance)
            {
                MoveToNext();
            }
        }

        private void UpdatePrey()
        {
            if (_prey != null && (Vector3.Distance(transform.position, _prey.position) > _loseRadius || _chaseTime > _maxChaseSeconds || !WithinLeash()))
            {
                StopChase(0f);
            }

            if (_prey == null && _rest <= 0f && WithinLeash())
            {
                _prey = Nearest();
                if (_prey != null)
                {
                    _chaseTime = 0f;
                    _agent.speed = _chaseSpeed;
                }
            }

            if (_prey != null)
            {
                _agent.SetDestination(_prey.position);
            }
        }

        private Transform Nearest()
        {
            _robots.Clear();
            foreach (var robot in FindObjectsByType<HtnAgentBehaviour>())
            {
                _robots.Add(robot.transform);
            }

            if (_player != null)
            {
                _robots.Add(_player);
            }

            Transform nearest = null;
            var best = _sightRadius;
            foreach (var candidate in _robots)
            {
                if (_ignoredUntil.TryGetValue(candidate, out var until) && Time.time < until)
                {
                    continue;
                }

                var distance = Vector3.Distance(transform.position, candidate.position);
                if (distance <= best)
                {
                    best = distance;
                    nearest = candidate;
                }
            }

            return nearest;
        }

        private bool WithinLeash()
        {
            return _waypoints.Count == 0 || _waypoints[Closest()] == null
                || Vector3.Distance(transform.position, _waypoints[Closest()].position) <= _leashRadius;
        }

        private void StopChase(float rest)
        {
            if (_prey != null)
            {
                _ignoredUntil[_prey] = Time.time + _ignoreSeconds;
            }

            _prey = null;
            _rest = rest;
            _agent.speed = _speed;
            _next = Closest();
            MoveToNext();
        }

        private int Closest()
        {
            var closest = 0;
            for (var i = 1; i < _waypoints.Count; i++)
            {
                if (_waypoints[i] != null && _waypoints[closest] != null
                    && Vector3.Distance(transform.position, _waypoints[i].position) < Vector3.Distance(transform.position, _waypoints[closest].position))
                {
                    closest = i;
                }
            }

            return closest;
        }

        private void MoveToNext()
        {
            if (_waypoints.Count == 0 || _agent == null || !_agent.isOnNavMesh)
            {
                return;
            }

            _agent.SetDestination(_waypoints[_next].position);
            _next = (_next + 1) % _waypoints.Count;
        }
    }
}
