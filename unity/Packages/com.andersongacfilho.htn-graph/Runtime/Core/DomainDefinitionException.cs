namespace HtnGraph
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;

    /// <summary>A domain element was defined with invalid or duplicate IDs or references.</summary>
    public sealed class DomainDefinitionException : Exception
    {
        /// <summary>Creates the exception for one or more problems.</summary>
        /// <param name="problems">Every problem found, in discovery order.</param>
        /// <exception cref="ArgumentNullException">problems is null.</exception>
        public DomainDefinitionException(IReadOnlyList<string> problems)
            : base(FormatMessage(problems))
        {
            Problems = new ReadOnlyCollection<string>(problems.ToArray());
        }

        /// <summary>Every problem found, in discovery order.</summary>
        public IReadOnlyList<string> Problems { get; }

        private static string FormatMessage(IReadOnlyList<string> problems)
        {
            if (problems == null)
            {
                throw new ArgumentNullException(nameof(problems));
            }

            return "Domain definition is invalid:\n- " + string.Join("\n- ", problems);
        }
    }
}
