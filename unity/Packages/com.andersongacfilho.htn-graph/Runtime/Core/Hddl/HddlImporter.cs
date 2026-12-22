namespace HtnGraph.Hddl
{
    using System;

    /// <summary>Reads ground HDDL into a Domain and a problem; malformed input becomes issues, never exceptions.</summary>
    public sealed class HddlImporter
    {
        private readonly HddlImportOptions _options;

        /// <summary>Creates an importer.</summary>
        /// <param name="options">Settings, or null for the defaults.</param>
        public HddlImporter(HddlImportOptions options = null)
        {
            _options = options ?? new HddlImportOptions();
        }

        /// <summary>Parses a domain file.</summary>
        /// <param name="text">The HDDL text.</param>
        /// <returns>The domain, the report and what is left to bind.</returns>
        /// <exception cref="ArgumentNullException">text is null.</exception>
        public HddlImportResult ImportDomain(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            return new HddlDomainReader(_options, Normalize(text)).Read();
        }

        /// <summary>Parses a problem file against a domain imported from HDDL.</summary>
        /// <param name="text">The HDDL text.</param>
        /// <param name="domain">The domain import the problem refers to.</param>
        /// <returns>The initial state, the roots and the report.</returns>
        /// <exception cref="ArgumentNullException">text or domain is null.</exception>
        public HddlProblemImportResult ImportProblem(string text, HddlImportResult domain)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            if (domain == null)
            {
                throw new ArgumentNullException(nameof(domain));
            }

            return new HddlProblemReader(_options, Normalize(text), domain).Read();
        }

        private static string Normalize(string text)
        {
            return text.Replace("\r\n", "\n");
        }
    }
}
