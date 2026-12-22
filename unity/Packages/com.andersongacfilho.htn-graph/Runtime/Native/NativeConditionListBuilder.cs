namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Conditions;
    using HtnGraph.World;

    /// <summary>
    /// Fluent builder of the conditions of a native constraint, one method per operator (the
    /// equivalent of <c>ConditionListBuilder</c>), given to <see cref="NativeDomain.AddConstraint"/>.
    /// Keys and String literals are interned at each call; the native core checks the conditions in
    /// order when the constraint is added and reports the first faulty one, ignoring later calls.
    /// </summary>
    public sealed class NativeConditionListBuilder
    {
        private readonly NativeDomain _domain;
        private readonly List<HtnNativeCondition> _conditions = new List<HtnNativeCondition>();

        internal NativeConditionListBuilder(NativeDomain domain)
        {
            _domain = domain;
        }

        /// <summary>Adds "key = value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Expected value.</param>
        /// <returns>This builder.</returns>
        public NativeConditionListBuilder Is(string key, WorldValue value)
        {
            return AddCondition(key, ConditionOperator.Equal, value);
        }

        /// <summary>Adds "key != value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Expected value.</param>
        /// <returns>This builder.</returns>
        public NativeConditionListBuilder IsNot(string key, WorldValue value)
        {
            return AddCondition(key, ConditionOperator.NotEqual, value);
        }

        /// <summary>Adds "key &gt; value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Expected number.</param>
        /// <returns>This builder.</returns>
        public NativeConditionListBuilder Greater(string key, WorldValue value)
        {
            return AddCondition(key, ConditionOperator.Greater, value);
        }

        /// <summary>Adds "key &lt; value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Expected number.</param>
        /// <returns>This builder.</returns>
        public NativeConditionListBuilder Less(string key, WorldValue value)
        {
            return AddCondition(key, ConditionOperator.Less, value);
        }

        /// <summary>Adds "key &gt;= value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Expected number.</param>
        /// <returns>This builder.</returns>
        public NativeConditionListBuilder GreaterOrEqual(string key, WorldValue value)
        {
            return AddCondition(key, ConditionOperator.GreaterOrEqual, value);
        }

        /// <summary>Adds "key &lt;= value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Expected number.</param>
        /// <returns>This builder.</returns>
        public NativeConditionListBuilder LessOrEqual(string key, WorldValue value)
        {
            return AddCondition(key, ConditionOperator.LessOrEqual, value);
        }

        /// <summary>Adds "key op expected" for any operator code (checked by the native core).</summary>
        /// <param name="key">World state key.</param>
        /// <param name="op">Condition operator.</param>
        /// <param name="expected">Expected value.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException">key is null.</exception>
        public NativeConditionListBuilder AddCondition(string key, ConditionOperator op, WorldValue expected)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            _conditions.Add(new HtnNativeCondition
            {
                Key = _domain.InternKey(key),
                Operator = (int)op,
                Expected = _domain.ToNativeLiteral(expected),
            });
            return this;
        }

        /// <summary>Adds the key, operator and expected value of a C# core condition.</summary>
        /// <param name="condition">The condition.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException">condition is null.</exception>
        public NativeConditionListBuilder AddCondition(Condition condition)
        {
            if (condition == null)
            {
                throw new ArgumentNullException(nameof(condition));
            }

            return AddCondition(condition.Key, condition.Operator, condition.Expected);
        }

        internal HtnNativeCondition[] ToArray()
        {
            return _conditions.ToArray();
        }
    }
}
