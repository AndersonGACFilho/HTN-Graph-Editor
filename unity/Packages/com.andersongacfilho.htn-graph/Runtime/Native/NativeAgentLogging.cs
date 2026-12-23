namespace HtnGraph.Native
{
    using System;
    using HtnGraph.Diagnostics;

    /// <summary>
    /// Turns the events of one <see cref="NativeCoreAgent"/> and its planner into the log lines
    /// <see cref="AgentLogging"/> writes for a C# agent (the same writer, attached to the native agent's events).
    /// </summary>
    public static class NativeAgentLogging
    {
        /// <summary>
        /// Subscribes to the agent's and its planner's events; disposing the result unsubscribes all.
        /// The planner trace is subscribed only when Debug is enabled at attach time.
        /// </summary>
        /// <param name="agent">The agent.</param>
        /// <param name="logger">The sink.</param>
        /// <returns>A handle that unsubscribes everything when disposed.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static IDisposable Attach(NativeCoreAgent agent, IHtnLogger logger)
        {
            if (agent == null)
            {
                throw new ArgumentNullException(nameof(agent));
            }

            if (logger == null)
            {
                throw new ArgumentNullException(nameof(logger));
            }

            return AgentLogging.Attach(
                agent.Id,
                agent.Planner.Options.MaxDepth,
                agent.Options.StallLimit,
                logger,
                new AgentLogging.AgentEvents(agent.Planner.TraceRecorded, agent.Planner.PlanBuilt, agent.PlanChanged, agent.Ticked, agent.Stopped));
        }
    }
}
