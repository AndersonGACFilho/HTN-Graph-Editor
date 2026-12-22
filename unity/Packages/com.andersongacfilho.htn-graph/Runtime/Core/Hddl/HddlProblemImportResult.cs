namespace HtnGraph.Hddl
{
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>Result of a problem import.</summary>
    public sealed class HddlProblemImportResult
    {
        internal HddlProblemImportResult(WorldState initialState, IReadOnlyList<CompoundTask> roots, ValidationReport report)
        {
            InitialState = initialState;
            Roots = roots;
            Report = report;
        }

        /// <summary>Initial state; null when the report holds an import Error.</summary>
        public WorldState InitialState { get; }

        /// <summary>Roots of the initial task network, in order; empty on error.</summary>
        public IReadOnlyList<CompoundTask> Roots { get; }

        /// <summary>Import issues.</summary>
        public ValidationReport Report { get; }
    }
}
