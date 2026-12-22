namespace HtnGraph.Demo.BehaviorTree
{
    using System.Collections.Generic;

    /// <summary>What SetRootTasksNode needs from an agent; HtnAgentBehaviour through RootTaskTarget, a fake in tests.</summary>
    public interface IRootTaskTarget
    {
        /// <summary>Current root ids.</summary>
        IReadOnlyList<string> RootIds { get; }

        /// <summary>Whether the agent is stopped.</summary>
        bool IsStopped { get; }

        /// <summary>Replaces the roots.</summary>
        /// <param name="rootIds">Compound task ids.</param>
        void SetRootTasks(string[] rootIds);

        /// <summary>Clears a stop.</summary>
        void Resume();
    }
}
