namespace HtnGraph.Execution
{
    /// <summary>Why the agent built a new plan.</summary>
    public enum ReplanTrigger
    {
        /// <summary>The agent had no plan (first tick or after a stop was cleared).</summary>
        NoPlan,

        /// <summary>Every task of the previous plan succeeded.</summary>
        PlanCompleted,

        /// <summary>The previous tick's action returned Failure.</summary>
        ActionFailed,

        /// <summary>Validation found an InfeasibleTask violation.</summary>
        InfeasibleTask,

        /// <summary>Validation found an UnjustifiedMethod violation.</summary>
        UnjustifiedMethod,

        /// <summary>RequestReplan or Resume was called.</summary>
        Requested,

        /// <summary>SetRootTasks was called.</summary>
        RootTasksChanged,

        /// <summary>The agent regained authority and starts without a plan.</summary>
        AuthorityGained,
    }
}
