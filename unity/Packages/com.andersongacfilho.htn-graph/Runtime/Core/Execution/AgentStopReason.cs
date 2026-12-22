namespace HtnGraph.Execution
{
    /// <summary>Why an agent stopped.</summary>
    public enum AgentStopReason
    {
        /// <summary>The goal condition holds.</summary>
        GoalReached,

        /// <summary>Planning produced no primitive task.</summary>
        NoPlan,

        /// <summary>Actions failed on StallLimit consecutive ticks.</summary>
        Stalled,
    }
}
