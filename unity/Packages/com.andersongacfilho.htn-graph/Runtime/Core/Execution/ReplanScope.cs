namespace HtnGraph.Execution
{
    /// <summary>What a replan replaced.</summary>
    public enum ReplanScope
    {
        /// <summary>A slice of the plan was redecomposed and spliced in.</summary>
        Partial,

        /// <summary>The plan was rebuilt from every root.</summary>
        Full,
    }
}
