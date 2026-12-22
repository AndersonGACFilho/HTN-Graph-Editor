namespace HtnGraph.Tests.Unity
{
    using HtnGraph.Execution;

    /// <summary>Attributed action that keeps running and records its abort in the blackboard.</summary>
    [HtnAction(Id)]
    public sealed class ProbeAction : HtnAction
    {
        /// <summary>The action id.</summary>
        public const string Id = "test.unity_probe";

        /// <inheritdoc/>
        public override TaskStatus Tick(AgentContext context)
        {
            return TaskStatus.Running;
        }

        /// <inheritdoc/>
        public override void OnAbort(AgentContext context)
        {
            context.Blackboard.Set("probe_aborted", true);
        }
    }
}
