namespace HtnGraph.Execution
{
    using System;

    /// <summary>Action built from delegates, used for lambdas written in code.</summary>
    public sealed class DelegateAction : HtnAction
    {
        private readonly Func<AgentContext, TaskStatus> _tick;
        private readonly Action<AgentContext> _onStart;
        private readonly Action<AgentContext, TaskStatus> _onEnd;
        private readonly Action<AgentContext> _onAbort;

        /// <summary>Creates the action; only <paramref name="tick"/> is required.</summary>
        /// <param name="tick">The tick.</param>
        /// <param name="onStart">Optional start hook.</param>
        /// <param name="onEnd">Optional end hook.</param>
        /// <param name="onAbort">Optional abort hook.</param>
        /// <exception cref="ArgumentNullException">tick is null.</exception>
        public DelegateAction(
            Func<AgentContext, TaskStatus> tick,
            Action<AgentContext> onStart = null,
            Action<AgentContext, TaskStatus> onEnd = null,
            Action<AgentContext> onAbort = null)
        {
            _tick = tick ?? throw new ArgumentNullException(nameof(tick));
            _onStart = onStart;
            _onEnd = onEnd;
            _onAbort = onAbort;
        }

        /// <inheritdoc/>
        public override void OnStart(AgentContext context)
        {
            _onStart?.Invoke(context);
        }

        /// <inheritdoc/>
        public override TaskStatus Tick(AgentContext context)
        {
            return _tick(context);
        }

        /// <inheritdoc/>
        public override void OnEnd(AgentContext context, TaskStatus status)
        {
            _onEnd?.Invoke(context, status);
        }

        /// <inheritdoc/>
        public override void OnAbort(AgentContext context)
        {
            _onAbort?.Invoke(context);
        }
    }
}
