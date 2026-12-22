namespace HtnGraph.Unity
{
    /// <summary>How often an agent ticks.</summary>
    public enum AgentTickMode
    {
        /// <summary>One tick per frame.</summary>
        EveryFrame,

        /// <summary>One tick each time the configured interval has elapsed, at most one per frame.</summary>
        FixedInterval,
    }
}
