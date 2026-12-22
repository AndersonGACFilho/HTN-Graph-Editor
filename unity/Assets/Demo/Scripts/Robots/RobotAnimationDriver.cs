namespace HtnGraph.Demo.Robots
{
    using UnityEngine;
    using UnityEngine.AI;

    /// <summary>Drives the robot's Animator from its NavMeshAgent and jump state.</summary>
    public sealed class RobotAnimationDriver : MonoBehaviour
    {
        private static readonly int SpeedParameter = Animator.StringToHash("Speed");
        private static readonly int JumpingParameter = Animator.StringToHash("Jumping");
        private static readonly int FallingParameter = Animator.StringToHash("Falling");

        private Animator _animator;
        private NavMeshAgent _agent;
        private RobotJumper _jumper;
        private float _waveUntil = float.NegativeInfinity;

        /// <summary>Plays the jump clip as a wave for <paramref name="seconds"/>.</summary>
        /// <param name="seconds">Duration.</param>
        public void Wave(float seconds)
        {
            _waveUntil = Time.time + seconds;
        }

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
            _agent = GetComponent<NavMeshAgent>();
            _jumper = GetComponent<RobotJumper>();
        }

        private void Update()
        {
            if (_animator == null)
            {
                return;
            }

            _animator.SetFloat(SpeedParameter, _agent != null && _agent.enabled ? _agent.velocity.magnitude : 0f);
            _animator.SetBool(JumpingParameter, (_jumper != null && _jumper.State == JumpState.Jumping) || Time.time < _waveUntil);
            _animator.SetBool(FallingParameter, _jumper != null && _jumper.State == JumpState.Fell);
        }
    }
}
