namespace HtnGraph.Demo.BehaviorTree
{
    /// <summary>Ticks children in order until one does not succeed.</summary>
    public sealed class SequenceNode : BehaviorNode
    {
        private readonly BehaviorNode[] _children;

        /// <summary>Creates the node.</summary>
        /// <param name="children">Children in order.</param>
        public SequenceNode(params BehaviorNode[] children)
        {
            _children = children;
        }

        /// <inheritdoc/>
        public override NodeStatus Tick()
        {
            foreach (var child in _children)
            {
                var status = child.Tick();
                if (status != NodeStatus.Success)
                {
                    return status;
                }
            }

            return NodeStatus.Success;
        }
    }
}
