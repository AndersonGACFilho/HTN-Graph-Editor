namespace HtnGraph.Execution
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;

    /// <summary>Description of one replan, for logs, the debugger and tests.</summary>
    public sealed class ReplanRecord
    {
        internal ReplanRecord(
            ReplanTrigger trigger,
            ReplanScope scope,
            PlanViolation violation,
            string targetCompoundId,
            int levelsClimbed,
            IReadOnlyList<string> excludedMethodIds,
            int spliceStart,
            IReadOnlyList<PrimitiveTask> discardedTasks,
            int insertedCount)
        {
            Trigger = trigger;
            Scope = scope;
            Violation = violation;
            TargetCompoundId = targetCompoundId;
            LevelsClimbed = levelsClimbed;
            ExcludedMethodIds = excludedMethodIds ?? Array.Empty<string>();
            SpliceStart = spliceStart;
            DiscardedTasks = discardedTasks ?? Array.Empty<PrimitiveTask>();
            InsertedCount = insertedCount;
        }

        /// <summary>Trigger of the replan.</summary>
        public ReplanTrigger Trigger { get; }

        /// <summary>Whether a slice or the whole plan was replaced.</summary>
        public ReplanScope Scope { get; }

        /// <summary>The violation that caused it; null for triggers other than InfeasibleTask and UnjustifiedMethod.</summary>
        public PlanViolation Violation { get; }

        /// <summary>Id of the Compound finally redecomposed; null for a full replan.</summary>
        public string TargetCompoundId { get; }

        /// <summary>Levels climbed above the first target before success (0 = first target succeeded).</summary>
        public int LevelsClimbed { get; }

        /// <summary>Ids of the Methods excluded in each attempt, one per attempt, in order.</summary>
        public IReadOnlyList<string> ExcludedMethodIds { get; }

        /// <summary>Absolute plan position where the new slice starts; 0 for a full replan.</summary>
        public int SpliceStart { get; }

        /// <summary>Tasks of the previous plan that were removed, in plan order.</summary>
        public IReadOnlyList<PrimitiveTask> DiscardedTasks { get; }

        /// <summary>Number of tasks inserted.</summary>
        public int InsertedCount { get; }
    }
}
