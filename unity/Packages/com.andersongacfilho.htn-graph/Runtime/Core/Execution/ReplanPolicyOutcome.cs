namespace HtnGraph.Execution
{
    /// <summary>The policy's answer for the tick, reported in the tick result.</summary>
    public readonly struct ReplanPolicyOutcome
    {
        internal ReplanPolicyOutcome(ReplanDecision decision, int consecutiveTicks, string reason)
        {
            Decision = decision;
            ConsecutiveTicks = consecutiveTicks;
            Reason = reason;
        }

        /// <summary>The decision.</summary>
        public ReplanDecision Decision { get; }

        /// <summary>Consecutive ticks the violation held, this one included.</summary>
        public int ConsecutiveTicks { get; }

        /// <summary>Short explanation, such as "violation held 2 of 3 ticks".</summary>
        public string Reason { get; }
    }
}
