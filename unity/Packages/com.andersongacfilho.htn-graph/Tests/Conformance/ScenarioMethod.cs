namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>A method of a fixture compound task.</summary>
    public sealed class ScenarioMethod
    {
        /// <summary>Creates the value with every field.</summary>
        /// <param name="id">Method ID in the spec's "compound.method" format.</param>
        /// <param name="preconditions">Preconditions in declaration order.</param>
        /// <param name="invariants">Invariants in declaration order.</param>
        /// <param name="subtasks">IDs of the subtasks, in port order; each names a primitive or a compound.</param>
        public ScenarioMethod(string id, IReadOnlyList<ScenarioCondition> preconditions, IReadOnlyList<ScenarioCondition> invariants, IReadOnlyList<string> subtasks)
        {
            Id = id;
            Preconditions = preconditions;
            Invariants = invariants;
            Subtasks = subtasks;
        }

        /// <summary>Method ID in the spec's "compound.method" format.</summary>
        public string Id { get; }

        /// <summary>Preconditions in declaration order.</summary>
        public IReadOnlyList<ScenarioCondition> Preconditions { get; }

        /// <summary>Invariants in declaration order.</summary>
        public IReadOnlyList<ScenarioCondition> Invariants { get; }

        /// <summary>IDs of the subtasks, in port order; each names a primitive or a compound.</summary>
        public IReadOnlyList<string> Subtasks { get; }
    }
}
