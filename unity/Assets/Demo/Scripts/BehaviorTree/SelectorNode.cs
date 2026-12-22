namespace HtnGraph.Demo.BehaviorTree
{
    /// <summary>Ticks children in order until one does not fail.</summary>
    public sealed class SelectorNode : BehaviorNode
    {
        private readonly BehaviorNode[] _children;

        /// <summary>Creates the node.</summary>
        /// <param name="children">Children in priority order.</param>
        public SelectorNode(params BehaviorNode[] children)
        {
            _children = children;
        }

        /// <inheritdoc/>
        public override NodeStatus Tick()
        {
            foreach (var child in _children)
            {
                var status = child.Tick();
                if (status != NodeStatus.Failure)
                {
                    return status;
                }
            }

            return NodeStatus.Failure;
        }
    }
}
