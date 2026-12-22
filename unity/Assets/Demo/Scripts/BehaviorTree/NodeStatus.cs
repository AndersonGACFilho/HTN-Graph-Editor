namespace HtnGraph.Demo.BehaviorTree
{
    /// <summary>Result of ticking a node.</summary>
    public enum NodeStatus
    {
        /// <summary>The node succeeded.</summary>
        Success,

        /// <summary>The node failed.</summary>
        Failure,

        /// <summary>The node needs more ticks.</summary>
        Running,
    }
}
