namespace HtnGraph.Demo.BehaviorTree
{
    using System;

    /// <summary>Succeeds when the predicate holds.</summary>
    public sealed class ConditionNode : BehaviorNode
    {
        private readonly Func<bool> _predicate;

        /// <summary>Creates the node.</summary>
        /// <param name="predicate">The condition.</param>
        public ConditionNode(Func<bool> predicate)
        {
            _predicate = predicate ?? throw new ArgumentNullException(nameof(predicate));
        }

        /// <inheritdoc/>
        public override NodeStatus Tick()
        {
            return _predicate() ? NodeStatus.Success : NodeStatus.Failure;
        }
    }
}
