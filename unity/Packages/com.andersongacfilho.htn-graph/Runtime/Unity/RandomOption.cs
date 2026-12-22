namespace HtnGraph.Unity
{
    using System;
    using HtnGraph.Planning;
    using UnityEngine;

    /// <summary>Random strategy seeded by the agent's seed or by a fixed seed.</summary>
    [Serializable]
    public sealed class RandomOption : MethodSelectionOption
    {
        [SerializeField]
        [Tooltip("Seed each agent with its own seed; otherwise use the fixed seed.")]
        private bool _useAgentSeed = true;

        [SerializeField]
        private int _fixedSeed;

        /// <inheritdoc/>
        public override IMethodSelectionStrategy CreateStrategy(int agentSeed)
        {
            return new RandomStrategy(_useAgentSeed ? agentSeed : _fixedSeed);
        }
    }
}
