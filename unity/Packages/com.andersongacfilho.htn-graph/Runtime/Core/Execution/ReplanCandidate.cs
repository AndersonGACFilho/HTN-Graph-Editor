namespace HtnGraph.Execution
{
    using System;

    /// <summary>A candidate replacement plan computed on demand for the policy.</summary>
    public sealed class ReplanCandidate
    {
        /// <summary>Creates a candidate.</summary>
        /// <param name="plan">The plan the agent would install.</param>
        /// <param name="scope">Whether it replaces a slice or the whole plan.</param>
        /// <exception cref="ArgumentNullException">plan is null.</exception>
        public ReplanCandidate(ExecutablePlan plan, ReplanScope scope)
        {
            Plan = plan ?? throw new ArgumentNullException(nameof(plan));
            Scope = scope;
        }

        /// <summary>The plan the agent would install.</summary>
        public ExecutablePlan Plan { get; }

        /// <summary>Whether it replaces a slice or the whole plan.</summary>
        public ReplanScope Scope { get; }
    }
}
