namespace HtnGraph.Tests.Conformance
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Execution;

    /// <summary>Action replaying the status script of one fixture primitive.</summary>
    public sealed class ScriptedAction : HtnAction
    {
        private readonly string _primitiveId;
        private readonly Queue<TaskStatus> _sharedScript;
        private readonly Action<string> _onAborted;

        /// <summary>Creates an action reading from a script queue shared by every instance of the same primitive.</summary>
        /// <param name="primitiveId">The fixture primitive id.</param>
        /// <param name="sharedScript">Statuses still to return; Success once empty.</param>
        /// <param name="onAborted">Receives the primitive id when the action is aborted.</param>
        public ScriptedAction(string primitiveId, Queue<TaskStatus> sharedScript, Action<string> onAborted)
        {
            _primitiveId = primitiveId;
            _sharedScript = sharedScript;
            _onAborted = onAborted;
        }

        /// <inheritdoc/>
        public override TaskStatus Tick(AgentContext context)
        {
            return _sharedScript.Count > 0 ? _sharedScript.Dequeue() : TaskStatus.Success;
        }

        /// <inheritdoc/>
        public override void OnAbort(AgentContext context)
        {
            _onAborted?.Invoke(_primitiveId);
        }
    }
}
