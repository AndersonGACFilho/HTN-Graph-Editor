namespace HtnGraph.Execution
{
    /// <summary>
    /// Base class of every executable action; one instance runs for one agent at a time. Each tick
    /// advances the world by at most one step, and an action that cannot make progress returns
    /// Failure instead of Running forever. Instances are reused, so OnStart resets per-execution state.
    /// </summary>
    public abstract class HtnAction
    {
        /// <summary>Called once before the first tick of an execution.</summary>
        /// <param name="context">The agent's context.</param>
        public virtual void OnStart(AgentContext context)
        {
        }

        /// <summary>Advances the action by at most one step of the world.</summary>
        /// <param name="context">The agent's context.</param>
        /// <returns>The status after this step.</returns>
        public abstract TaskStatus Tick(AgentContext context);

        /// <summary>Called once after a tick returned Success or Failure.</summary>
        /// <param name="context">The agent's context.</param>
        /// <param name="status">The terminal status.</param>
        public virtual void OnEnd(AgentContext context, TaskStatus status)
        {
        }

        /// <summary>Called once when a running action is interrupted, instead of OnEnd.</summary>
        /// <param name="context">The agent's context.</param>
        public virtual void OnAbort(AgentContext context)
        {
        }
    }
}
