namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>A primitive task of a fixture domain.</summary>
    public sealed class ScenarioPrimitive
    {
        /// <summary>Creates the value with every field.</summary>
        /// <param name="id">Task identifier, shared by the spec (task name) and the plugin (task ID).</param>
        /// <param name="preconditions">Preconditions in declaration order.</param>
        /// <param name="effects">Effects in declaration order.</param>
        public ScenarioPrimitive(string id, IReadOnlyList<ScenarioCondition> preconditions, IReadOnlyList<ScenarioEffect> effects)
        {
            Id = id;
            Preconditions = preconditions;
            Effects = effects;
        }

        /// <summary>Task identifier, shared by the spec (task name) and the plugin (task ID).</summary>
        public string Id { get; }

        /// <summary>Preconditions in declaration order.</summary>
        public IReadOnlyList<ScenarioCondition> Preconditions { get; }

        /// <summary>Effects in declaration order.</summary>
        public IReadOnlyList<ScenarioEffect> Effects { get; }
    }
}
