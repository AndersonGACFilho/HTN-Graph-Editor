namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;

    /// <summary>A feasibility failure: a method and the conditions it failed.</summary>
    public sealed class InfeasibleMethod
    {
        /// <summary>Creates the entry.</summary>
        /// <param name="method">The method that was not feasible.</param>
        /// <param name="failedConditions">Its failed preconditions then failed invariants.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public InfeasibleMethod(Method method, IReadOnlyList<UnsatisfiedCondition> failedConditions)
        {
            Method = method ?? throw new ArgumentNullException(nameof(method));
            FailedConditions = failedConditions ?? throw new ArgumentNullException(nameof(failedConditions));
        }

        /// <summary>The method that was not feasible.</summary>
        public Method Method { get; }

        /// <summary>Its failed preconditions then failed invariants, in declaration order.</summary>
        public IReadOnlyList<UnsatisfiedCondition> FailedConditions { get; }
    }
}
