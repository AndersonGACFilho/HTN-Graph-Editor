namespace HtnGraph.Conditions
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.World;

    /// <summary>Fluent builder of a condition list, one method per operator.</summary>
    public sealed class ConditionListBuilder
    {
        private readonly List<Condition> _conditions = new List<Condition>();

        /// <summary>Creates an empty builder.</summary>
        public ConditionListBuilder()
        {
        }

        /// <summary>Adds "key = value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Expected value.</param>
        /// <returns>This builder.</returns>
        public ConditionListBuilder Is(string key, WorldValue value)
        {
            return AddCondition(new Condition(key, ConditionOperator.Equal, value));
        }

        /// <summary>Adds "key != value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Expected value.</param>
        /// <returns>This builder.</returns>
        public ConditionListBuilder IsNot(string key, WorldValue value)
        {
            return AddCondition(new Condition(key, ConditionOperator.NotEqual, value));
        }

        /// <summary>Adds "key &gt; value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Expected number.</param>
        /// <returns>This builder.</returns>
        public ConditionListBuilder Greater(string key, WorldValue value)
        {
            return AddCondition(new Condition(key, ConditionOperator.Greater, value));
        }

        /// <summary>Adds "key &lt; value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Expected number.</param>
        /// <returns>This builder.</returns>
        public ConditionListBuilder Less(string key, WorldValue value)
        {
            return AddCondition(new Condition(key, ConditionOperator.Less, value));
        }

        /// <summary>Adds "key &gt;= value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Expected number.</param>
        /// <returns>This builder.</returns>
        public ConditionListBuilder GreaterOrEqual(string key, WorldValue value)
        {
            return AddCondition(new Condition(key, ConditionOperator.GreaterOrEqual, value));
        }

        /// <summary>Adds "key &lt;= value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Expected number.</param>
        /// <returns>This builder.</returns>
        public ConditionListBuilder LessOrEqual(string key, WorldValue value)
        {
            return AddCondition(new Condition(key, ConditionOperator.LessOrEqual, value));
        }

        /// <summary>Adds an existing condition.</summary>
        /// <param name="condition">The condition.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException">condition is null.</exception>
        public ConditionListBuilder AddCondition(Condition condition)
        {
            _conditions.Add(condition ?? throw new ArgumentNullException(nameof(condition)));
            return this;
        }

        /// <summary>Snapshot of the conditions added so far, in order.</summary>
        /// <returns>A new read-only list.</returns>
        public IReadOnlyList<Condition> ToList()
        {
            return _conditions.ToArray();
        }
    }
}
