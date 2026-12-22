namespace HtnGraph.Execution
{
    /// <summary>Kind of a plan violation.</summary>
    public enum PlanViolationKind
    {
        /// <summary>A primitive task's preconditions no longer hold where it would execute.</summary>
        InfeasibleTask,

        /// <summary>A method's conditions no longer hold where its span is validated.</summary>
        UnjustifiedMethod,
    }
}
