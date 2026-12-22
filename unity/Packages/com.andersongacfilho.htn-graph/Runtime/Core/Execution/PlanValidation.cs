namespace HtnGraph.Execution
{
    using System;

    /// <summary>Outcome of validating a remaining plan.</summary>
    public sealed class PlanValidation
    {
        private PlanValidation()
        {
        }

        /// <summary>Creates an outcome holding a violation.</summary>
        /// <param name="violation">The first violation.</param>
        /// <exception cref="ArgumentNullException">violation is null.</exception>
        public PlanValidation(PlanViolation violation)
        {
            Violation = violation ?? throw new ArgumentNullException(nameof(violation));
        }

        /// <summary>A valid outcome.</summary>
        public static PlanValidation Valid { get; } = new PlanValidation();

        /// <summary>The first violation, or null when the plan is valid.</summary>
        public PlanViolation Violation { get; }

        /// <summary>True when there is no violation.</summary>
        public bool IsValid => Violation == null;
    }
}
