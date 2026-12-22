namespace HtnGraph.Execution
{
    using System;

    /// <summary>Replans only after the same violation persists for N consecutive ticks.</summary>
    public sealed class PersistenceReplanPolicy : IReplanPolicy
    {
        /// <summary>Creates the policy.</summary>
        /// <param name="requiredTicks">Consecutive ticks the violation must hold; 1 replans at once.</param>
        /// <exception cref="ArgumentOutOfRangeException">Required ticks less than 1.</exception>
        public PersistenceReplanPolicy(int requiredTicks)
        {
            if (requiredTicks < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(requiredTicks), requiredTicks, "Required ticks must be at least 1, got " + requiredTicks + ".");
            }

            RequiredTicks = requiredTicks;
        }

        /// <summary>Consecutive ticks the violation must hold.</summary>
        public int RequiredTicks { get; }

        /// <inheritdoc/>
        public ReplanDecision ShouldReplan(ReplanPolicyContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (context.ConsecutiveTicks >= RequiredTicks)
            {
                context.Explain("violation held " + context.ConsecutiveTicks + " ticks");
                return ReplanDecision.Replan;
            }

            context.Explain("violation held " + context.ConsecutiveTicks + " of " + RequiredTicks + " ticks");
            return ReplanDecision.Continue;
        }

        /// <inheritdoc/>
        public void Reset()
        {
        }
    }
}
