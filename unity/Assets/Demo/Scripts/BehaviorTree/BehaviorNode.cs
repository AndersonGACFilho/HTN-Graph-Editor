namespace HtnGraph.Demo.BehaviorTree
{
    /// <summary>A Behavior Tree node.</summary>
    public abstract class BehaviorNode
    {
        /// <summary>Ticks the node.</summary>
        /// <returns>The node's status.</returns>
        public abstract NodeStatus Tick();
    }
}
