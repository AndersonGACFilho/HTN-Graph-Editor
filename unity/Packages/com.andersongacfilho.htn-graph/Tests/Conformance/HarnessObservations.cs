namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;
    using HtnGraph.Execution;

    /// <summary>What the plugin did beyond the spec's observable output.</summary>
    public sealed class HarnessObservations
    {
        internal HarnessObservations(IReadOnlyList<KeyValuePair<int, string>> aborts, AgentStopReason? stopReason)
        {
            Aborts = aborts;
            StopReason = stopReason;
        }

        /// <summary>Primitive ids whose running action was aborted, in order, with the tick.</summary>
        public IReadOnlyList<KeyValuePair<int, string>> Aborts { get; }

        /// <summary>Stop reason of the agent at the end, or null.</summary>
        public AgentStopReason? StopReason { get; }
    }
}
