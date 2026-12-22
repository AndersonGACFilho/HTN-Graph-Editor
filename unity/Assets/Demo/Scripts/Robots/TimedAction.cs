namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Execution;

    /// <summary>Base of actions that run for a fixed time, measured with the agent's delta time.</summary>
    public abstract class TimedAction : HtnAction
    {
        private readonly float _seconds;
        private float _elapsed;

        /// <summary>Creates the action.</summary>
        /// <param name="seconds">Duration.</param>
        protected TimedAction(float seconds)
        {
            _seconds = seconds;
        }

        /// <inheritdoc/>
        public override void OnStart(AgentContext context)
        {
            _elapsed = 0f;
            Begin(context);
        }

        /// <inheritdoc/>
        public override TaskStatus Tick(AgentContext context)
        {
            _elapsed += (float)context.DeltaTime;
            Step(context, _elapsed / _seconds);
            return _elapsed >= _seconds ? TaskStatus.Success : TaskStatus.Running;
        }

        /// <summary>Called once when the action starts.</summary>
        /// <param name="context">The agent's context.</param>
        protected virtual void Begin(AgentContext context)
        {
        }

        /// <summary>Called every tick with the elapsed fraction.</summary>
        /// <param name="context">The agent's context.</param>
        /// <param name="progress">Elapsed fraction of the duration.</param>
        protected virtual void Step(AgentContext context, float progress)
        {
        }
    }
}
