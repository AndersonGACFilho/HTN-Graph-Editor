namespace HtnGraph.Execution
{
    /// <summary>Status an action returns from one tick.</summary>
    public enum TaskStatus
    {
        /// <summary>Still in progress; tick again next agent tick.</summary>
        Running,

        /// <summary>Finished successfully.</summary>
        Success,

        /// <summary>Finished without achieving its purpose.</summary>
        Failure,
    }
}
