namespace HtnGraph.Unity
{
    using System;
    using HtnGraph.Planning;
    using UnityEngine;

    /// <summary>Wraps any [Serializable] IMethodSelectionStrategy with a public parameterless constructor.</summary>
    [Serializable]
    public sealed class SerializedStrategyOption : MethodSelectionOption
    {
        [SerializeReference]
        private IMethodSelectionStrategy _strategy;

        /// <summary>Creates an empty option (depth-first until a strategy is assigned).</summary>
        public SerializedStrategyOption()
        {
        }

        internal SerializedStrategyOption(IMethodSelectionStrategy strategy)
        {
            _strategy = strategy;
        }

        internal IMethodSelectionStrategy Strategy => _strategy;

        /// <summary>Returns a deep copy of the serialized strategy, so agents never share an instance.</summary>
        /// <param name="agentSeed">Unused.</param>
        /// <returns>The copy, or a depth-first strategy when none is assigned.</returns>
        public override IMethodSelectionStrategy CreateStrategy(int agentSeed)
        {
            if (_strategy == null)
            {
                return new DepthFirstStrategy();
            }

            var type = _strategy.GetType();
            return (IMethodSelectionStrategy)JsonUtility.FromJson(JsonUtility.ToJson(_strategy), type);
        }
    }
}
