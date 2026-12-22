namespace HtnGraph.Execution
{
    using System.Collections.Generic;
    using HtnGraph.Domain;

    /// <summary>A plan replacement and why it happened.</summary>
    public sealed class PlanChange
    {
        internal PlanChange(
            long tickIndex,
            ExecutablePlan previousPlan,
            ExecutablePlan newPlan,
            ReplanTrigger trigger,
            PlanViolation violation,
            IReadOnlyList<ITask> unplannedRoots,
            ReplanRecord replan = null)
        {
            TickIndex = tickIndex;
            PreviousPlan = previousPlan;
            NewPlan = newPlan;
            Trigger = trigger;
            Violation = violation;
            UnplannedRoots = unplannedRoots;
            Replan = replan;
        }

        /// <summary>Tick in which the plan was replaced.</summary>
        public long TickIndex { get; }

        /// <summary>Plan discarded, with its cursor at the moment it was cut (Empty when there was none).</summary>
        public ExecutablePlan PreviousPlan { get; }

        /// <summary>Plan adopted (Empty when planning produced no task).</summary>
        public ExecutablePlan NewPlan { get; }

        /// <summary>Why the plan was replaced.</summary>
        public ReplanTrigger Trigger { get; }

        /// <summary>Violation behind the trigger, or null.</summary>
        public PlanViolation Violation { get; }

        /// <summary>Roots the planner could not plan.</summary>
        public IReadOnlyList<ITask> UnplannedRoots { get; }

        /// <summary>What the replan replaced.</summary>
        public ReplanRecord Replan { get; }
    }
}
