namespace HtnGraph.Demo.BehaviorTree
{
    using System;
    using System.Linq;

    /// <summary>Points the HTN agent at the given roots; always succeeds. Resumes a stopped agent at most every 2 s.</summary>
    public sealed class SetRootTasksNode : BehaviorNode
    {
        /// <summary>Minimum time between two resumes of the same agent.</summary>
        public const float ResumeIntervalSeconds = 2f;

        private readonly IRootTaskTarget _agent;
        private readonly string[] _rootIds;
        private readonly Func<float> _clock;
        private float _lastResume = float.NegativeInfinity;

        /// <summary>Creates the node.</summary>
        /// <param name="agent">The agent.</param>
        /// <param name="clock">Current time in seconds.</param>
        /// <param name="rootIds">Compound task ids.</param>
        public SetRootTasksNode(IRootTaskTarget agent, Func<float> clock, params string[] rootIds)
        {
            _agent = agent ?? throw new ArgumentNullException(nameof(agent));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _rootIds = rootIds;
        }

        /// <inheritdoc/>
        public override NodeStatus Tick()
        {
            if (!_agent.RootIds.SequenceEqual(_rootIds, StringComparer.Ordinal))
            {
                _agent.SetRootTasks(_rootIds);
            }
            else if (_agent.IsStopped && _clock() - _lastResume >= ResumeIntervalSeconds)
            {
                _lastResume = _clock();
                _agent.Resume();
            }

            return NodeStatus.Success;
        }
    }
}
