namespace HtnGraph.Execution
{
    /// <summary>Always replans (the spec's behavior and the default).</summary>
    public sealed class ImmediateReplanPolicy : IReplanPolicy
    {
        /// <inheritdoc/>
        public ReplanDecision ShouldReplan(ReplanPolicyContext context)
        {
            context?.Explain("immediate");
            return ReplanDecision.Replan;
        }

        /// <inheritdoc/>
        public void Reset()
        {
        }
    }
}
