namespace HtnGraph.Execution
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>First point at which the remaining plan stopped being valid.</summary>
    public sealed class PlanViolation
    {
        /// <summary>Creates a violation.</summary>
        /// <param name="kind">Which level failed.</param>
        /// <param name="planIndex">Position in the remaining plan.</param>
        /// <param name="stateBeforeViolation">Snapshot of the simulated state reaching that position.</param>
        /// <param name="replanTarget">Compound task to decompose again, or null.</param>
        /// <param name="method">Method whose conditions failed; null for an infeasible task.</param>
        /// <param name="task">Primitive task that cannot execute; null for an unjustified method.</param>
        /// <param name="failedConditions">Conditions that failed, in check order.</param>
        /// <param name="failedConditionKeys">Distinct keys of the failed conditions.</param>
        /// <exception cref="ArgumentNullException">The state or a list is null.</exception>
        /// <exception cref="ArgumentException">The method or task required by the kind is null.</exception>
        public PlanViolation(
            PlanViolationKind kind,
            int planIndex,
            IReadOnlyWorldState stateBeforeViolation,
            CompoundTask replanTarget,
            Method method,
            PrimitiveTask task,
            IReadOnlyList<UnsatisfiedCondition> failedConditions,
            IReadOnlyList<string> failedConditionKeys)
        {
            if (kind == PlanViolationKind.UnjustifiedMethod && method == null)
            {
                throw new ArgumentException("An unjustified method needs its method.", nameof(method));
            }

            if (kind == PlanViolationKind.InfeasibleTask && task == null)
            {
                throw new ArgumentException("An infeasible task needs its task.", nameof(task));
            }

            Kind = kind;
            PlanIndex = planIndex;
            StateBeforeViolation = stateBeforeViolation ?? throw new ArgumentNullException(nameof(stateBeforeViolation));
            ReplanTarget = replanTarget;
            Method = method;
            Task = task;
            FailedConditions = failedConditions ?? throw new ArgumentNullException(nameof(failedConditions));
            FailedConditionKeys = failedConditionKeys ?? throw new ArgumentNullException(nameof(failedConditionKeys));
        }

        /// <summary>Which level failed.</summary>
        public PlanViolationKind Kind { get; }

        /// <summary>Position in the remaining plan where validation stopped.</summary>
        public int PlanIndex { get; }

        /// <summary>Snapshot of the simulated state reaching that position.</summary>
        public IReadOnlyWorldState StateBeforeViolation { get; }

        /// <summary>Compound task to decompose again, or null when no record contains the position.</summary>
        public CompoundTask ReplanTarget { get; }

        /// <summary>Method whose conditions failed; null for an infeasible task.</summary>
        public Method Method { get; }

        /// <summary>Primitive task that cannot execute; null for an unjustified method.</summary>
        public PrimitiveTask Task { get; }

        /// <summary>Conditions that failed, with the constraint each belongs to and the value found, in check order.</summary>
        public IReadOnlyList<UnsatisfiedCondition> FailedConditions { get; }

        /// <summary>Distinct keys of the failed conditions in order of first appearance (the spec's report).</summary>
        public IReadOnlyList<string> FailedConditionKeys { get; }
    }
}
