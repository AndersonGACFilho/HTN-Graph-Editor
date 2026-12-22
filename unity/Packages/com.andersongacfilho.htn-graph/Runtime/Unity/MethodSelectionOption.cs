namespace HtnGraph.Unity
{
    using System;
    using HtnGraph.Planning;

    /// <summary>Inspector choice of a method selection strategy, built per agent.</summary>
    [Serializable]
    public abstract class MethodSelectionOption
    {
        /// <summary>Creates the strategy of one agent from its seed.</summary>
        /// <param name="agentSeed">The agent's seed.</param>
        /// <returns>A new strategy, never shared between agents.</returns>
        public abstract IMethodSelectionStrategy CreateStrategy(int agentSeed);
    }
}
