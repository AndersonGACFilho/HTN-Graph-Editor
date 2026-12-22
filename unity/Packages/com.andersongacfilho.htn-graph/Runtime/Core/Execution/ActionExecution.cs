namespace HtnGraph.Execution
{
    using System;
    using HtnGraph.Domain;

    /// <summary>One execution of an action for one primitive task; enforces the lifecycle order.</summary>
    public sealed class ActionExecution
    {
        /// <summary>Wraps an instance rented for <paramref name="task"/>.</summary>
        /// <param name="task">The primitive task being executed.</param>
        /// <param name="action">The action instance.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public ActionExecution(PrimitiveTask task, HtnAction action)
        {
            Task = task ?? throw new ArgumentNullException(nameof(task));
            Action = action ?? throw new ArgumentNullException(nameof(action));
        }

        /// <summary>Primitive task being executed.</summary>
        public PrimitiveTask Task { get; }

        /// <summary>The action instance.</summary>
        public HtnAction Action { get; }

        /// <summary>Current lifecycle state.</summary>
        public ActionExecutionState State { get; private set; }

        /// <summary>Status of the last tick, or null before the first.</summary>
        public TaskStatus? LastStatus { get; private set; }

        /// <summary>Calls OnStart on the first call, then Tick, then OnEnd when the status is terminal.</summary>
        /// <param name="context">The agent's context.</param>
        /// <returns>The status of this tick.</returns>
        /// <exception cref="InvalidOperationException">The execution has ended, or the action returned an undefined status.</exception>
        public TaskStatus Tick(AgentContext context)
        {
            if (State == ActionExecutionState.Ended || State == ActionExecutionState.Aborted)
            {
                throw new InvalidOperationException("Action '" + Task.ActionId + "' of task '" + Task.Id + "' has already ended.");
            }

            if (State == ActionExecutionState.NotStarted)
            {
                Action.OnStart(context);
                State = ActionExecutionState.Running;
            }

            var status = Action.Tick(context);
            if (status != TaskStatus.Running && status != TaskStatus.Success && status != TaskStatus.Failure)
            {
                throw new InvalidOperationException("Action '" + Task.ActionId + "' returned undefined status " + (int)status + ".");
            }

            LastStatus = status;
            if (status != TaskStatus.Running)
            {
                State = ActionExecutionState.Ended;
                Action.OnEnd(context, status);
            }

            return status;
        }

        /// <summary>Calls OnAbort when the execution is running; returns whether it did.</summary>
        /// <param name="context">The agent's context.</param>
        /// <returns>Whether OnAbort was called.</returns>
        public bool Abort(AgentContext context)
        {
            if (State != ActionExecutionState.Running)
            {
                return false;
            }

            State = ActionExecutionState.Aborted;
            Action.OnAbort(context);
            return true;
        }
    }
}
