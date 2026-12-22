namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Demo.Mechanics;
    using UnityEngine;
    using UnityEngine.AI;

    /// <summary>IRobotNavigator over the robot's NavMeshAgent and RobotJumper.</summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(RobotJumper))]
    public sealed class RobotNavigator : MonoBehaviour, IRobotNavigator
    {
        private NavMeshAgent _agent;
        private RobotJumper _jumper;
        private NavMeshPath _path;

        /// <inheritdoc/>
        public Vector3 Position => transform.position;

        /// <inheritdoc/>
        public JumpState JumpState => Jumper.State;

        private NavMeshAgent Agent => _agent != null ? _agent : _agent = GetComponent<NavMeshAgent>();

        private RobotJumper Jumper => _jumper != null ? _jumper : _jumper = GetComponent<RobotJumper>();

        /// <inheritdoc/>
        public bool TrySetDestination(Vector3 target)
        {
            if (!Agent.isActiveAndEnabled || !Agent.isOnNavMesh)
            {
                return false;
            }

            _path ??= new NavMeshPath();
            if (!Agent.CalculatePath(target, _path) || _path.status != NavMeshPathStatus.PathComplete)
            {
                return false;
            }

            return Agent.SetPath(_path);
        }

        /// <inheritdoc/>
        public void ResetPath()
        {
            if (Agent.isActiveAndEnabled && Agent.isOnNavMesh)
            {
                Agent.ResetPath();
            }
        }

        /// <inheritdoc/>
        public bool IsOnJumpLink(out JumpLink link)
        {
            link = null;
            if (!Agent.isActiveAndEnabled || !Agent.isOnOffMeshLink)
            {
                return false;
            }

            var owner = Agent.currentOffMeshLinkData.owner as Component;
            link = owner != null ? owner.GetComponent<JumpLink>() : null;
            return link != null;
        }

        /// <inheritdoc/>
        public void BeginJump(JumpLink link)
        {
            Jumper.BeginJump(link);
        }

        private void Awake()
        {
            Agent.autoTraverseOffMeshLink = false;
        }
    }
}
