namespace HtnGraph.Tests.Execution
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Execution;

    /// <summary>Test double that logs lifecycle calls and returns scripted statuses.</summary>
    public sealed class RecordingAction : HtnAction
    {
        private readonly Queue<TaskStatus> _statuses;

        /// <summary>Creates the double; once the script runs out, Tick returns Running.</summary>
        /// <param name="statuses">Statuses returned by successive ticks.</param>
        public RecordingAction(params TaskStatus[] statuses)
        {
            _statuses = new Queue<TaskStatus>(statuses);
        }

        /// <summary>Calls made so far, for example "OnStart", "Tick", "OnEnd:Success" and "OnAbort".</summary>
        public List<string> Calls { get; } = new List<string>();

        /// <summary>When true, OnStart throws.</summary>
        public bool ThrowOnStart { get; set; }

        /// <summary>When true, Tick throws.</summary>
        public bool ThrowOnTick { get; set; }

        /// <inheritdoc/>
        public override void OnStart(AgentContext context)
        {
            Calls.Add("OnStart");
            if (ThrowOnStart)
            {
                throw new InvalidOperationException("start failed");
            }
        }

        /// <inheritdoc/>
        public override TaskStatus Tick(AgentContext context)
        {
            Calls.Add("Tick");
            if (ThrowOnTick)
            {
                throw new InvalidOperationException("tick failed");
            }

            return _statuses.Count > 0 ? _statuses.Dequeue() : TaskStatus.Running;
        }

        /// <inheritdoc/>
        public override void OnEnd(AgentContext context, TaskStatus status)
        {
            Calls.Add("OnEnd:" + status);
        }

        /// <inheritdoc/>
        public override void OnAbort(AgentContext context)
        {
            Calls.Add("OnAbort");
        }
    }
}
