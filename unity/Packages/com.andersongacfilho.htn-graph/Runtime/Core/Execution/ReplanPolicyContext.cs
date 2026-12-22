namespace HtnGraph.Execution
{
    using System;
    using HtnGraph.World;

    /// <summary>What a policy sees when an unjustified Method is found.</summary>
    public sealed class ReplanPolicyContext
    {
        private readonly Func<ReplanCandidate> _candidateFactory;
        private ReplanCandidate _candidate;

        /// <summary>Creates a context.</summary>
        /// <param name="violation">The violation found this tick.</param>
        /// <param name="consecutiveTicks">Consecutive ticks with the same violation, this one included.</param>
        /// <param name="currentPlan">The plan currently executing.</param>
        /// <param name="currentState">The agent's current blackboard.</param>
        /// <param name="candidateFactory">Builds the replacement the agent would install; may return null.</param>
        public ReplanPolicyContext(
            PlanViolation violation, int consecutiveTicks, ExecutablePlan currentPlan, IReadOnlyWorldState currentState, Func<ReplanCandidate> candidateFactory)
        {
            Violation = violation;
            ConsecutiveTicks = consecutiveTicks;
            CurrentPlan = currentPlan;
            CurrentState = currentState;
            _candidateFactory = candidateFactory;
        }

        /// <summary>The violation found this tick (always UnjustifiedMethod).</summary>
        public PlanViolation Violation { get; }

        /// <summary>Consecutive ticks, this one included, on which the same violation was found.</summary>
        public int ConsecutiveTicks { get; }

        /// <summary>The plan currently executing.</summary>
        public ExecutablePlan CurrentPlan { get; }

        /// <summary>The agent's current blackboard.</summary>
        public IReadOnlyWorldState CurrentState { get; }

        /// <summary>Whether GetCandidate was called.</summary>
        public bool CandidateBuilt { get; private set; }

        /// <summary>The policy's explanation of its decision, or null.</summary>
        public string Reason { get; private set; }

        /// <summary>Builds the replacement the agent would install, at most once per tick; null when none exists.</summary>
        /// <returns>The candidate, or null.</returns>
        public ReplanCandidate GetCandidate()
        {
            if (!CandidateBuilt)
            {
                CandidateBuilt = true;
                _candidate = _candidateFactory?.Invoke();
            }

            return _candidate;
        }

        /// <summary>Records the reason of the decision, reported in the tick result.</summary>
        /// <param name="reason">Short explanation, such as "violation held 2 of 3 ticks".</param>
        public void Explain(string reason)
        {
            Reason = reason;
        }
    }
}
