namespace HtnGraph.Execution
{
    /// <summary>Decides whether an unjustified Method replans now or keeps executing; an instance belongs to one agent.</summary>
    public interface IReplanPolicy
    {
        /// <summary>Called once per tick while an UnjustifiedMethod violation is present.</summary>
        /// <param name="context">What the policy sees.</param>
        /// <returns>Replan now, or continue this tick.</returns>
        ReplanDecision ShouldReplan(ReplanPolicyContext context);

        /// <summary>Forgets per-plan state; the agent calls it whenever a new plan is installed.</summary>
        void Reset();
    }
}
