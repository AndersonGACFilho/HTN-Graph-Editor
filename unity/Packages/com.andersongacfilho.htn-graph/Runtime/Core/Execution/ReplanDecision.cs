namespace HtnGraph.Execution
{
    /// <summary>Decision of a replan policy.</summary>
    public enum ReplanDecision
    {
        /// <summary>Replan now.</summary>
        Replan,

        /// <summary>Keep executing the current plan this tick.</summary>
        Continue,
    }
}
