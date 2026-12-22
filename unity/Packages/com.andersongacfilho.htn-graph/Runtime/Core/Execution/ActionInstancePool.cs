namespace HtnGraph.Execution
{
    using System;
    using System.Collections.Generic;

    /// <summary>Reuses action instances of one agent; never shared between agents.</summary>
    public sealed class ActionInstancePool
    {
        /// <summary>Default number of idle instances kept per action ID.</summary>
        public const int DefaultCapacityPerAction = 4;

        private readonly ActionRegistry _registry;
        private readonly int _capacityPerAction;
        private readonly Dictionary<string, Stack<HtnAction>> _idle = new Dictionary<string, Stack<HtnAction>>(StringComparer.Ordinal);

        /// <summary>Creates a pool over a registry.</summary>
        /// <param name="registry">The registry that creates instances.</param>
        /// <param name="capacityPerAction">Idle instances kept per action ID.</param>
        /// <exception cref="ArgumentNullException">registry is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">capacityPerAction is negative.</exception>
        public ActionInstancePool(ActionRegistry registry, int capacityPerAction = DefaultCapacityPerAction)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            if (capacityPerAction < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacityPerAction), capacityPerAction, "Must not be negative.");
            }

            _capacityPerAction = capacityPerAction;
        }

        /// <summary>Returns an idle instance for the ID or creates one.</summary>
        /// <param name="actionId">The action ID.</param>
        /// <returns>An instance.</returns>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">No action is registered with the ID.</exception>
        public HtnAction Rent(string actionId)
        {
            if (actionId != null && _idle.TryGetValue(actionId, out var stack) && stack.Count > 0)
            {
                return stack.Pop();
            }

            return _registry.Create(actionId);
        }

        /// <summary>Gives an instance back after OnEnd or OnAbort.</summary>
        /// <param name="actionId">The action ID.</param>
        /// <param name="action">The instance.</param>
        /// <exception cref="ArgumentNullException">actionId or action is null.</exception>
        public void Return(string actionId, HtnAction action)
        {
            if (actionId == null)
            {
                throw new ArgumentNullException(nameof(actionId));
            }

            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            if (!_idle.TryGetValue(actionId, out var stack))
            {
                stack = new Stack<HtnAction>();
                _idle.Add(actionId, stack);
            }

            if (stack.Count < _capacityPerAction)
            {
                stack.Push(action);
            }
        }
    }
}
