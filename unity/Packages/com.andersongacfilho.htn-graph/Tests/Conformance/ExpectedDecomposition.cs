namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>Expected decomposition record.</summary>
    public sealed class ExpectedDecomposition
    {
        /// <summary>Method ID.</summary>
        public string Method { get; set; }

        /// <summary>Compound task ID.</summary>
        public string Compound { get; set; }

        /// <summary>First plan index of the method's span.</summary>
        public int Start { get; set; }

        /// <summary>Plan index one past the method's span.</summary>
        public int End { get; set; }

        /// <summary>Decomposition depth of the method.</summary>
        public int Depth { get; set; }

        /// <summary>Feasible method IDs in the order the strategy offered them.</summary>
        public List<string> Candidates { get; set; }

        /// <summary>Method IDs tried before this one and discarded by backtracking.</summary>
        public List<string> Failed { get; set; }
    }
}
