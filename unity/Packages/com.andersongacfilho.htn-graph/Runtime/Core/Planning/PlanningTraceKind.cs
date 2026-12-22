namespace HtnGraph.Planning
{
    /// <summary>Kind of a planning trace entry.</summary>
    public enum PlanningTraceKind
    {
        /// <summary>A root task is about to be planned.</summary>
        RootStarted,

        /// <summary>A compound task was expanded and the strategy returned its order.</summary>
        CompoundExpanded,

        /// <summary>A method's decomposition succeeded.</summary>
        MethodApplied,

        /// <summary>A method's decomposition failed and was rolled back.</summary>
        MethodFailed,

        /// <summary>A primitive task was added to the plan.</summary>
        PrimitivePlanned,

        /// <summary>A primitive task's preconditions failed.</summary>
        PrimitiveRejected,

        /// <summary>A compound task was not expanded because of the depth limit.</summary>
        DepthLimitReached,

        /// <summary>The first root that could not be planned.</summary>
        RootUnplanned,
    }
}
