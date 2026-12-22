namespace HtnGraph.Execution
{
    /// <summary>Result of a partial replan attempt chain.</summary>
    public sealed class PartialReplanOutcome
    {
        internal PartialReplanOutcome(bool succeeded, ExecutablePlan plan, bool replacesRunningAction, ReplanRecord record)
        {
            Succeeded = succeeded;
            Plan = plan;
            ReplacesRunningAction = replacesRunningAction;
            Record = record;
        }

        /// <summary>Whether a splice at some level produced a valid plan.</summary>
        public bool Succeeded { get; }

        /// <summary>The repaired plan when Succeeded; otherwise the unchanged input plan.</summary>
        public ExecutablePlan Plan { get; }

        /// <summary>Whether the running action at the cursor was replaced and must be aborted.</summary>
        public bool ReplacesRunningAction { get; }

        /// <summary>The replan, also for a failed chain (its excluded methods and levels tried).</summary>
        public ReplanRecord Record { get; }
    }
}
