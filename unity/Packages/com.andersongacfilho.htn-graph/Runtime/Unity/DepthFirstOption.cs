namespace HtnGraph.Unity
{
    using System;
    using HtnGraph.Planning;

    /// <summary>Depth-first strategy: methods in declaration order (the default).</summary>
    [Serializable]
    public sealed class DepthFirstOption : MethodSelectionOption
    {
        /// <inheritdoc/>
        public override IMethodSelectionStrategy CreateStrategy(int agentSeed)
        {
            return new DepthFirstStrategy();
        }
    }
}
