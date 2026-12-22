namespace HtnGraph.Hddl
{
    using System.Collections.Generic;
    using HtnGraph.Domain;

    /// <summary>Result of an export.</summary>
    public sealed class HddlExportResult
    {
        internal HddlExportResult(bool succeeded, string text, HddlLossReport losses, ValidationReport validation, IReadOnlyDictionary<string, string> nameMap)
        {
            Succeeded = succeeded;
            Text = text;
            Losses = losses;
            Validation = validation;
            NameMap = nameMap;
        }

        /// <summary>False when the domain failed structural validation; Text is empty then.</summary>
        public bool Succeeded { get; }

        /// <summary>The HDDL text, LF line endings, ending with a newline.</summary>
        public string Text { get; }

        /// <summary>What the export lost.</summary>
        public HddlLossReport Losses { get; }

        /// <summary>The validation report the exporter ran before writing.</summary>
        public ValidationReport Validation { get; }

        /// <summary>Plugin id or key to HDDL name, for every name written.</summary>
        public IReadOnlyDictionary<string, string> NameMap { get; }
    }
}
