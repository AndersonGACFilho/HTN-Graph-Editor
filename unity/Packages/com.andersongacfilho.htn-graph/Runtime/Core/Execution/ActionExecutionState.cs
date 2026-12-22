namespace HtnGraph.Execution
{
    /// <summary>Lifecycle state of one action execution.</summary>
    public enum ActionExecutionState
    {
        /// <summary>Not ticked yet.</summary>
        NotStarted,

        /// <summary>Started; the last tick returned Running.</summary>
        Running,

        /// <summary>A tick returned Success or Failure and OnEnd was called.</summary>
        Ended,

        /// <summary>Interrupted while running; OnAbort was called.</summary>
        Aborted,
    }
}
