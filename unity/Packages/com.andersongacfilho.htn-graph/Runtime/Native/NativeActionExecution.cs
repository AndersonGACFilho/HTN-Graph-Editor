namespace HtnGraph.Native
{
    using HtnGraph.Domain;
    using HtnGraph.Execution;

    /// <summary>
    /// What a <see cref="NativeCoreAgent"/> reports of the execution of its current primitive: the C#
    /// <see cref="ActionExecution"/> as a read-only view, since the native core drives the lifecycle.
    /// </summary>
    public sealed class NativeActionExecution
    {
        internal NativeActionExecution(PrimitiveTask task, HtnAction action)
        {
            Task = task;
            Action = action;
        }

        /// <summary>Primitive task being executed.</summary>
        public PrimitiveTask Task { get; }

        /// <summary>The action instance.</summary>
        public HtnAction Action { get; }

        /// <summary>Current lifecycle state.</summary>
        public ActionExecutionState State { get; internal set; }

        /// <summary>Status of the last tick, or null before the first.</summary>
        public TaskStatus? LastStatus { get; internal set; }
    }
}
