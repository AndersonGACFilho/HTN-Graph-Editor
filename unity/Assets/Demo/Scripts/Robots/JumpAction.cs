namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Execution;

    /// <summary>Jumps across one of the platform route's links; Running until landed or recovered.</summary>
    public sealed class JumpAction : HtnAction
    {
        private readonly int _linkIndex;
        private bool _fell;
        private bool _started;

        /// <summary>Creates the action for the link at <paramref name="linkIndex"/> of the platform route.</summary>
        /// <param name="linkIndex">Index in RobotServices.JumpRoute.</param>
        public JumpAction(int linkIndex)
        {
            _linkIndex = linkIndex;
        }

        /// <inheritdoc/>
        public override void OnStart(AgentContext context)
        {
            _fell = false;
            _started = false;
            if (context.TryGet<RobotServices>(out var services) && _linkIndex < services.JumpRoute.Count && services.JumpRoute[_linkIndex] != null
                && context.TryGet<IRobotNavigator>(out var navigator))
            {
                navigator.BeginJump(services.JumpRoute[_linkIndex]);
                _started = true;
            }
        }

        /// <inheritdoc/>
        public override TaskStatus Tick(AgentContext context)
        {
            if (!_started || !context.TryGet<IRobotNavigator>(out var navigator))
            {
                return TaskStatus.Failure;
            }

            switch (navigator.JumpState)
            {
                case JumpState.Landed:
                    return _fell ? TaskStatus.Failure : TaskStatus.Success;
                case JumpState.Fell:
                    _fell = true;
                    return TaskStatus.Running;
                case JumpState.Idle:
                    return _fell ? TaskStatus.Failure : TaskStatus.Running;
                default:
                    return TaskStatus.Running;
            }
        }

        /// <inheritdoc/>
        public override void OnAbort(AgentContext context)
        {
            if (context.TryGet<IRobotNavigator>(out var navigator) && navigator.JumpState != JumpState.Jumping)
            {
                navigator.ResetPath();
            }
        }
    }
}
