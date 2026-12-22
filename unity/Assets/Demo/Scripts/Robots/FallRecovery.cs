namespace HtnGraph.Demo.Robots
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.AI;

    /// <summary>Sends a robot that fell off the level back to the nearest checkpoint.</summary>
    public sealed class FallRecovery : MonoBehaviour
    {
        [SerializeField]
        private float _killHeight = -6f;

        [SerializeField]
        private float _recoverySeconds = 1f;

        [SerializeField]
        private List<Transform> _checkpoints = new List<Transform>();

        private float _belowTimer;

        /// <summary>Checkpoints a fallen robot returns to.</summary>
        public List<Transform> Checkpoints => _checkpoints;

        private void Update()
        {
            if (transform.position.y > _killHeight)
            {
                _belowTimer = 0f;
                return;
            }

            _belowTimer += Time.deltaTime;
            if (_belowTimer < _recoverySeconds)
            {
                return;
            }

            _belowTimer = 0f;
            if (TryGetComponent<Rigidbody>(out var body))
            {
                body.isKinematic = true;
                body.useGravity = false;
            }

            var target = Nearest();
            if (TryGetComponent<NavMeshAgent>(out var agent))
            {
                agent.enabled = true;
                agent.updatePosition = true;
                agent.Warp(target);
            }
            else
            {
                transform.position = target;
            }

            if (TryGetComponent<RobotJumper>(out var jumper))
            {
                jumper.ResetState();
            }
        }

        private Vector3 Nearest()
        {
            var best = transform.position;
            var bestDistance = float.PositiveInfinity;
            foreach (var checkpoint in _checkpoints)
            {
                if (checkpoint == null)
                {
                    continue;
                }

                var flat = new Vector3(checkpoint.position.x - transform.position.x, 0f, checkpoint.position.z - transform.position.z);
                if (flat.sqrMagnitude < bestDistance)
                {
                    bestDistance = flat.sqrMagnitude;
                    best = checkpoint.position;
                }
            }

            return best;
        }
    }
}
