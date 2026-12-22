namespace HtnGraph.Conditions
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.World;

    /// <summary>
    /// Evaluates ordered lists of constraints, as methods and primitives hold them; a free-logic constraint is
    /// evaluated through its logic and reported without a key.
    /// </summary>
    public static class ConstraintEvaluation
    {
        /// <summary>Whether every condition of every constraint holds; stops at the first failure.</summary>
        /// <param name="constraints">The constraints, in evaluation order.</param>
        /// <param name="state">The state to test.</param>
        /// <returns>Whether all constraints hold; true for an empty list.</returns>
        /// <exception cref="ArgumentNullException">An argument or a reached element is null.</exception>
        public static bool AreSatisfied(IReadOnlyList<Constraint> constraints, IReadOnlyWorldState state)
        {
            RequireArguments(constraints, state);
            for (var i = 0; i < constraints.Count; i++)
            {
                if (!Element(constraints, i).IsSatisfied(state))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Every failing condition, constraints and conditions in declaration order.</summary>
        /// <param name="constraints">The constraints, in evaluation order.</param>
        /// <param name="state">The state to test.</param>
        /// <returns>The failing conditions; empty when everything holds.</returns>
        /// <exception cref="ArgumentNullException">An argument or a reached element is null.</exception>
        public static IReadOnlyList<UnsatisfiedCondition> FindUnsatisfied(
            IReadOnlyList<Constraint> constraints, IReadOnlyWorldState state)
        {
            RequireArguments(constraints, state);
            var unsatisfied = new List<UnsatisfiedCondition>();
            for (var i = 0; i < constraints.Count; i++)
            {
                Element(constraints, i).AddUnsatisfied(state, unsatisfied);
            }

            return unsatisfied;
        }

        /// <summary>
        /// Keys of the failing conditions, distinct, in order of first appearance (the spec's report).
        /// </summary>
        /// <param name="constraints">The constraints, in evaluation order.</param>
        /// <param name="state">The state to test.</param>
        /// <returns>The keys.</returns>
        /// <exception cref="ArgumentNullException">An argument or a reached element is null.</exception>
        public static IReadOnlyList<string> FindUnsatisfiedKeys(
            IReadOnlyList<Constraint> constraints, IReadOnlyWorldState state)
        {
            var keys = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in FindUnsatisfied(constraints, state))
            {
                if (!entry.IsOpaque && seen.Add(entry.Condition.Key))
                {
                    keys.Add(entry.Condition.Key);
                }
            }

            return keys;
        }

        private static void RequireArguments(IReadOnlyList<Constraint> constraints, IReadOnlyWorldState state)
        {
            if (constraints == null)
            {
                throw new ArgumentNullException(nameof(constraints));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }
        }

        private static Constraint Element(IReadOnlyList<Constraint> constraints, int index)
        {
            return constraints[index] ?? throw new ArgumentNullException(nameof(constraints), "A constraint is null");
        }
    }
}
