namespace HtnGraph.Execution
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;

    /// <summary>Result of one agent tick.</summary>
    public sealed class AgentTickResult
    {
        internal AgentTickResult(
            long tickIndex,
            PrimitiveTask task,
            TaskStatus? status,
            ReplanTrigger? replanTrigger,
            IReadOnlyList<PrimitiveTask> plannedTasks,
            IReadOnlyList<PrimitiveTask> remainingPlan,
            PlanViolation violation,
            PrimitiveTask abortedTask,
            AgentStopReason? stopReason,
            string message,
            bool waitingForPlanning = false,
            bool skippedWithoutAuthority = false)
        {
            TickIndex = tickIndex;
            Task = task;
            Status = status;
            ReplanTrigger = replanTrigger;
            PlannedTasks = plannedTasks ?? Array.Empty<PrimitiveTask>();
            RemainingPlan = remainingPlan ?? Array.Empty<PrimitiveTask>();
            Violation = violation;
            AbortedTask = abortedTask;
            StopReason = stopReason;
            Message = message;
            WaitingForPlanning = waitingForPlanning;
            SkippedWithoutAuthority = skippedWithoutAuthority;
        }

        /// <summary>Number of the tick, starting at 1.</summary>
        public long TickIndex { get; }

        /// <summary>Primitive executed in this tick, or null.</summary>
        public PrimitiveTask Task { get; }

        /// <summary>Status returned by the executed action, or null.</summary>
        public TaskStatus? Status { get; }

        /// <summary>Whether a new plan was built in this tick.</summary>
        public bool Replanned => ReplanTrigger.HasValue;

        /// <summary>Why the plan was rebuilt, or null.</summary>
        public ReplanTrigger? ReplanTrigger { get; }

        /// <summary>Tasks of the new plan when Replanned, else empty.</summary>
        public IReadOnlyList<PrimitiveTask> PlannedTasks { get; }

        /// <summary>Tasks still pending after this tick.</summary>
        public IReadOnlyList<PrimitiveTask> RemainingPlan { get; }

        /// <summary>Violation that triggered the replan, or null.</summary>
        public PlanViolation Violation { get; }

        /// <summary>Primitive whose running action was aborted in this tick, or null.</summary>
        public PrimitiveTask AbortedTask { get; }

        /// <summary>Stop reason when the agent stopped in this tick or was already stopped.</summary>
        public AgentStopReason? StopReason { get; }

        /// <summary>Short human-readable note, or null.</summary>
        public string Message { get; }

        /// <summary>True when the tick needed a plan and is waiting for the planning queue.</summary>
        public bool WaitingForPlanning { get; }

        /// <summary>True when the tick did nothing because the instance lacks authority.</summary>
        public bool SkippedWithoutAuthority { get; }

        /// <summary>The replan of this tick, or null when the tick did not replan.</summary>
        public ReplanRecord Replan { get; internal set; }

        /// <summary>The replan policy's answer, on ticks where it was consulted.</summary>
        public ReplanPolicyOutcome? PolicyOutcome { get; internal set; }
    }
}
