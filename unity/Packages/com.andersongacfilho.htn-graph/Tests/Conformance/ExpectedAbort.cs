namespace HtnGraph.Tests.Conformance
{
    /// <summary>Expected OnAbort call.</summary>
    public sealed class ExpectedAbort
    {
        /// <summary>Tick during which the action was aborted.</summary>
        public int Tick { get; set; }

        /// <summary>Primitive ID of the aborted action.</summary>
        public string Task { get; set; }
    }
}
