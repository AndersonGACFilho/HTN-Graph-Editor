namespace HtnGraph
{
    using System;
    using HtnGraph.Domain;

    /// <summary>A task implements ITask but is neither a PrimitiveTask nor a CompoundTask.</summary>
    public sealed class UnknownTaskTypeException : Exception
    {
        /// <summary>Creates the exception for a task.</summary>
        /// <param name="task">The offending task.</param>
        /// <exception cref="ArgumentNullException">task is null.</exception>
        public UnknownTaskTypeException(ITask task)
            : base("Task '" + (task ?? throw new ArgumentNullException(nameof(task))).Id + "' has unsupported type "
                + task.GetType().FullName + "; use PrimitiveTask or CompoundTask")
        {
            TaskType = task.GetType();
        }

        /// <summary>Runtime type of the offending task.</summary>
        public Type TaskType { get; }
    }
}
