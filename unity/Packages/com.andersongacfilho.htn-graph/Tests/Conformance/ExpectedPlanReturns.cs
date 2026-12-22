namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;

    /// <summary>Expected method returns of one plan segment.</summary>
    public sealed class ExpectedPlanReturns
    {
        /// <summary>Why the segment ended: violation, replan, failure or end.</summary>
        public string Reason { get; set; }

        /// <summary>Return of each method span of the segment.</summary>
        public List<ExpectedMethodReturn> Returns { get; set; }
    }
}
