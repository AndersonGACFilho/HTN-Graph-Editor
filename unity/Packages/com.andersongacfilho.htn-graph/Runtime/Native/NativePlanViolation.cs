namespace HtnGraph.Native
{
    using System.Collections.Generic;
    using HtnGraph.Execution;
    using HtnGraph.World;

    /// <summary>
    /// The first point at which a remaining plan stopped being valid, as the native validator found it (the
    /// C# core's <c>PlanViolation</c> on native indices).
    /// </summary>
    public sealed class NativePlanViolation
    {
        internal NativePlanViolation(
            PlanViolationKind kind,
            int planIndex,
            IReadOnlyWorldState stateBeforeViolation,
            int replanTarget,
            int method,
            int task,
            IReadOnlyList<NativeUnsatisfiedCondition> failedConditions,
            IReadOnlyList<string> failedConditionKeys)
        {
            Kind = kind;
            PlanIndex = planIndex;
            StateBeforeViolation = stateBeforeViolation;
            ReplanTarget = replanTarget;
            Method = method;
            Task = task;
            FailedConditions = failedConditions;
            FailedConditionKeys = failedConditionKeys;
        }

        /// <summary>Which level failed.</summary>
        public PlanViolationKind Kind { get; }

        /// <summary>Position in the remaining plan where validation stopped.</summary>
        public int PlanIndex { get; }

        /// <summary>Snapshot of the simulated state reaching that position, as a C# core state keyed by name.</summary>
        public IReadOnlyWorldState StateBeforeViolation { get; }

        /// <summary>Compound id to decompose again, or -1 when no record contains the position.</summary>
        public int ReplanTarget { get; }

        /// <summary>Method id whose conditions failed; -1 for an infeasible task.</summary>
        public int Method { get; }

        /// <summary>Primitive id that cannot execute; -1 for an unjustified method.</summary>
        public int Task { get; }

        /// <summary>Conditions that failed, with the constraint each belongs to and the value found, in check order.</summary>
        public IReadOnlyList<NativeUnsatisfiedCondition> FailedConditions { get; }

        /// <summary>Distinct keys of the failed conditions in order of first appearance.</summary>
        public IReadOnlyList<string> FailedConditionKeys { get; }
    }
}
