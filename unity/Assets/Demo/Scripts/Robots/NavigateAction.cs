namespace HtnGraph.Demo.Robots
{
    using System;
    using HtnGraph.Execution;
    using UnityEngine;

    /// <summary>
    /// Navigation primitive shared by the demo's domains: walks to a target recomputed every tick,
    /// fails on no progress and stops at once when aborted.
    /// </summary>
    public sealed class NavigateAction : HtnAction
    {
        /// <summary>Distance the target must move before the destination is reset.</summary>
        public const float RerouteDistance = 0.25f;

        /// <summary>Distance the robot must cover within stuckSeconds to count as progressing.</summary>
        public const float ProgressDistance = 0.1f;

        /// <summary>Default distance at which a walk succeeds.</summary>
        public const float DefaultArriveDistance = 0.6f;

        /// <summary>Default time without progress after which a walk fails.</summary>
        public const float DefaultStuckSeconds = 2f;

        private readonly Func<AgentContext, Vector3?> _target;
        private readonly Action<AgentContext> _onStart;
        private readonly float _arriveDistance;
        private readonly float _stuckSeconds;
        private Vector3 _destination;
        private bool _hasDestination;
        private bool _routeFailed;
        private Vector3 _progressAnchor;
        private float _stuckTimer;

        /// <summary>Creates the action; the target delegate is evaluated every tick and may return null when there is none.</summary>
        /// <param name="target">Target of the walk, evaluated every tick.</param>
        /// <param name="arriveDistance">Distance at which the walk succeeds.</param>
        /// <param name="stuckSeconds">Time without progress after which the walk fails.</param>
        /// <param name="onStart">Optional hook run before the first target evaluation (the patrol advances its cursor here).</param>
        /// <exception cref="ArgumentNullException">target is null.</exception>
        public NavigateAction(Func<AgentContext, Vector3?> target, float arriveDistance = DefaultArriveDistance, float stuckSeconds = DefaultStuckSeconds, Action<AgentContext> onStart = null)
        {
            _target = target ?? throw new ArgumentNullException(nameof(target));
            _arriveDistance = arriveDistance;
            _stuckSeconds = stuckSeconds;
            _onStart = onStart;
        }

        /// <inheritdoc/>
        public override void OnStart(AgentContext context)
        {
            _hasDestination = false;
            _routeFailed = false;
            _stuckTimer = 0f;
            _onStart?.Invoke(context);
            if (!context.TryGet<IRobotNavigator>(out var navigator))
            {
                return;
            }

            _progressAnchor = navigator.Position;
            var target = _target(context);
            if (target.HasValue)
            {
                Route(navigator, target.Value);
            }
        }

        /// <inheritdoc/>
        public override TaskStatus Tick(AgentContext context)
        {
            if (!context.TryGet<IRobotNavigator>(out var navigator))
            {
                Debug.LogError("[HTN] Robot '" + context.AgentId + "' has no IRobotNavigator.");
                return TaskStatus.Failure;
            }

            if (navigator.JumpState == JumpState.Fell)
            {
                return TaskStatus.Failure;
            }

            if (navigator.JumpState == JumpState.Jumping)
            {
                _progressAnchor = navigator.Position;
                _stuckTimer = 0f;
                return TaskStatus.Running;
            }

            var target = _target(context);
            if (!target.HasValue || _routeFailed)
            {
                return TaskStatus.Failure;
            }

            if (Vector3.Distance(navigator.Position, target.Value) <= _arriveDistance)
            {
                return TaskStatus.Success;
            }

            if (!_hasDestination || Vector3.Distance(target.Value, _destination) > RerouteDistance)
            {
                if (!Route(navigator, target.Value))
                {
                    return TaskStatus.Failure;
                }
            }

            if (navigator.IsOnJumpLink(out var link))
            {
                navigator.BeginJump(link);
                return TaskStatus.Running;
            }

            if (Vector3.Distance(navigator.Position, _progressAnchor) >= ProgressDistance)
            {
                _progressAnchor = navigator.Position;
                _stuckTimer = 0f;
                return TaskStatus.Running;
            }

            _stuckTimer += (float)context.DeltaTime;
            return _stuckTimer >= _stuckSeconds ? TaskStatus.Failure : TaskStatus.Running;
        }

        /// <inheritdoc/>
        public override void OnEnd(AgentContext context, TaskStatus status)
        {
            Stop(context);
        }

        /// <inheritdoc/>
        public override void OnAbort(AgentContext context)
        {
            Stop(context);
        }

        private static void Stop(AgentContext context)
        {
            if (context.TryGet<IRobotNavigator>(out var navigator))
            {
                navigator.ResetPath();
            }
        }

        private bool Route(IRobotNavigator navigator, Vector3 target)
        {
            _destination = target;
            _hasDestination = true;
            _routeFailed = !navigator.TrySetDestination(target);
            return !_routeFailed;
        }
    }
}
