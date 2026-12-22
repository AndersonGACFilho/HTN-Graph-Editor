namespace HtnGraph.Demo.Mechanics
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.AI;

    /// <summary>Enemy patrolling waypoints on the NavMesh.</summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class Enemy : MonoBehaviour
    {
        [SerializeField]
        private List<Transform> _waypoints = new List<Transform>();

        [SerializeField]
        private float _threatRadius = 6f;

        [SerializeField]
        private float _speed = 2f;

        [SerializeField]
        private float _waypointReachDistance = 0.5f;

        private NavMeshAgent _agent;
        private int _next;

        /// <summary>Distance under which robots consider the enemy near.</summary>
        public float ThreatRadius => _threatRadius;

        /// <summary>Patrol waypoints in loop order.</summary>
        public List<Transform> Waypoints => _waypoints;

        private void Start()
        {
            _agent = GetComponent<NavMeshAgent>();
            _agent.speed = _speed;
            MoveToNext();
        }

        private void Update()
        {
            if (_agent != null && _agent.isOnNavMesh && !_agent.pathPending && _agent.remainingDistance < _waypointReachDistance)
            {
                MoveToNext();
            }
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
