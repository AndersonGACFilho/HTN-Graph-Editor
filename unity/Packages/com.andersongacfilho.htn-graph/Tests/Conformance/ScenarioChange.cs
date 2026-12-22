namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>A scripted world state change applied at one sensor update.</summary>
    public sealed class ScenarioChange
    {
        /// <summary>Creates the value with every field.</summary>
        /// <param name="update">Sensor update index: 0 before the first tick, n after tick n.</param>
        /// <param name="facts">Facts written at that update, in file order.</param>
        public ScenarioChange(int update, IReadOnlyList<KeyValuePair<string, ScenarioValue>> facts)
        {
            Update = update;
            Facts = facts;
        }

        /// <summary>Sensor update index: 0 before the first tick, n after tick n.</summary>
        public int Update { get; }

        /// <summary>Facts written at that update, in file order.</summary>
        public IReadOnlyList<KeyValuePair<string, ScenarioValue>> Facts { get; }
    }
}
