namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>Expected plan violation.</summary>
    public sealed class ExpectedViolation
    {
        /// <summary>INFEASIBLE_TASK or UNJUSTIFIED_METHOD.</summary>
        public string Kind { get; set; }

        /// <summary>Plan index where the violation was found.</summary>
        public int PlanIndex { get; set; }

        /// <summary>Compound ID to redecompose, or null.</summary>
        public string ReplanTarget { get; set; }

        /// <summary>Method ID that failed, or null.</summary>
        public string Method { get; set; }

        /// <summary>Keys of the conditions that failed.</summary>
        public List<string> FailedConditions { get; set; }
    }
}
