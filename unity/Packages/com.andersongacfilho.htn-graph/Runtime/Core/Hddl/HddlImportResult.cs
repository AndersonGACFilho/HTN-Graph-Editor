namespace HtnGraph.Hddl
{
    using System.Collections.Generic;
    using HtnGraph.Domain;

    /// <summary>Result of a domain import.</summary>
    public sealed class HddlImportResult
    {
        internal HddlImportResult(
            Domain domain,
            ValidationReport report,
            IReadOnlyList<string> unboundPrimitiveIds,
            IReadOnlyDictionary<string, string> nameMap,
            string hddlName,
            IReadOnlyList<string> predicates,
            IReadOnlyDictionary<string, string> keys,
            IReadOnlyDictionary<string, CompoundTask> tasks)
        {
            Domain = domain;
            Report = report;
            UnboundPrimitiveIds = unboundPrimitiveIds;
            NameMap = nameMap;
            HddlName = hddlName;
            Predicates = predicates;
            Keys = keys;
            Tasks = tasks;
        }

        /// <summary>The imported domain; null when the report holds an import Error.</summary>
        public Domain Domain { get; }

        /// <summary>Import issues (codes hddl-…) followed by the DomainValidator report of the domain.</summary>
        public ValidationReport Report { get; }

        /// <summary>Ids of Primitives with no action bound, in declaration order.</summary>
        public IReadOnlyList<string> UnboundPrimitiveIds { get; }

        /// <summary>HDDL name to plugin id or key, for every element read.</summary>
        public IReadOnlyDictionary<string, string> NameMap { get; }

        /// <summary>The (domain n) name, lower case.</summary>
        internal string HddlName { get; }

        /// <summary>Declared predicates (HDDL names), in declaration order.</summary>
        internal IReadOnlyList<string> Predicates { get; }

        /// <summary>HDDL predicate name to world-state key.</summary>
        internal IReadOnlyDictionary<string, string> Keys { get; }

        /// <summary>HDDL task name to Compound.</summary>
        internal IReadOnlyDictionary<string, CompoundTask> Tasks { get; }
    }
}
