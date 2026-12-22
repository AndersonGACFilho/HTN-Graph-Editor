namespace HtnGraph.Tests.Conformance
{
    /// <summary>Expected return of one method span.</summary>
    public sealed class ExpectedMethodReturn
    {
        /// <summary>Method ID.</summary>
        public string Method { get; set; }

        /// <summary>Discounted return of the span, rounded to 6 decimals.</summary>
        public double Value { get; set; }

        /// <summary>Primitive steps the span executed.</summary>
        public int Steps { get; set; }

        /// <summary>Elapsed time of the span.</summary>
        public double Duration { get; set; }

        /// <summary>Whether the span ran to its end.</summary>
        public bool Complete { get; set; }
    }
}
