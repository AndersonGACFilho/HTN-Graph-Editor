namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Demo.Mechanics;
    using UnityEngine;
    using UnityEngine.AI;

    /// <summary>Moves a robot across a JumpLink with a parabolic jump.</summary>
    public sealed class RobotJumper : MonoBehaviour
    {
        [SerializeField]
        private float _jumpSeconds = 0.6f;

        [SerializeField]
        private float _apexHeight = 1.2f;

        [SerializeField]
        private float _landingSearchRadius = 0.5f;

        private NavMeshAgent _agent;
        private JumpLink _link;
        private Vector3 _from;
        private Vector3 _to;
        private float _progress;

        /// <summary>Link of the current or last jump, or null.</summary>
        public JumpLink CurrentLink => _link;

        /// <summary>Progress of the current or last jump.</summary>
        public JumpState State { get; private set; }

        /// <summary>Starts a jump across the link.</summary>
        /// <param name="link">The link.</param>
        public void BeginJump(JumpLink link)
        {
            if (link == null || State == JumpState.Jumping)
            {
                return;
            }

            _agent = _agent != null ? _agent : GetComponent<NavMeshAgent>();
            _link = link;
            _from = transform.position;
            _to = link.End;
            _progress = 0f;
            State = JumpState.Jumping;
            if (_agent != null)
            {
                _agent.updatePosition = false;
            }
        }

        /// <summary>Returns to Idle after a recovery.</summary>
        public void ResetState()
        {
            State = JumpState.Idle;
        }

        private void Update()
        {
            if (State != JumpState.Jumping)
            {
                return;
            }

            _progress = Mathf.Min(1f, _progress + (Time.deltaTime / _jumpSeconds));
            var position = Vector3.Lerp(_from, _to, _progress);
            position.y += 4f * _apexHeight * _progress * (1f - _progress);
            transform.position = position;
            if (_progress < 1f)
            {
                return;
            }

            if (_link.IsUsable && NavMesh.SamplePosition(_to, out var hit, _landingSearchRadius, NavMesh.AllAreas))
            {
                State = JumpState.Landed;
                if (_agent != null)
                {
                    _agent.CompleteOffMeshLink();
                    _agent.Warp(hit.position);
                    _agent.updatePosition = true;
                }

                return;
            }

            State = JumpState.Fell;
            if (_agent != null)
            {
                _agent.enabled = false;
            }

            if (!TryGetComponent<Rigidbody>(out var body))
            {
                body = gameObject.AddComponent<Rigidbody>();
            }

            body.isKinematic = false;
            body.useGravity = true;
        }
    }
}
