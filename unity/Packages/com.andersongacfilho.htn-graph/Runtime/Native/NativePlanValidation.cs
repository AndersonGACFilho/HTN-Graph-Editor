namespace HtnGraph.Native
{
    /// <summary>Outcome of a native validation of a remaining plan (the C# core's <c>PlanValidation</c> on native indices).</summary>
    public sealed class NativePlanValidation
    {
        internal NativePlanValidation(NativePlanViolation violation)
        {
            Violation = violation;
        }

        /// <summary>A valid outcome.</summary>
        public static NativePlanValidation Valid { get; } = new NativePlanValidation(null);

        /// <summary>The first violation, or null when the plan is valid.</summary>
        public NativePlanViolation Violation { get; }

        /// <summary>True when there is no violation.</summary>
        public bool IsValid => Violation == null;
    }
}
