namespace HtnGraph.Execution
{
    /// <summary>How the agent repairs a plan that stopped being valid.</summary>
    public enum ReplanMode
    {
        /// <summary>Always plan again from every root (the spec's behavior).</summary>
        Full,

        /// <summary>Redecompose the lowest violated ancestor first, climbing toward the root.</summary>
        Partial,
    }
}
