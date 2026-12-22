namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>Keeps the declaration order of the methods; the default strategy. Stateless and shareable.</summary>
    [Serializable]
    public sealed class DepthFirstStrategy : IMethodSelectionStrategy
    {
        /// <summary>Returns <paramref name="feasibleMethods"/> unchanged.</summary>
        /// <param name="task">Compound task being decomposed.</param>
        /// <param name="feasibleMethods">Methods whose preconditions and invariants hold, in declaration order.</param>
        /// <param name="depth">Decomposition depth; ignored.</param>
        /// <param name="state">Simulated world state; ignored.</param>
        /// <returns>The very list received.</returns>
        /// <exception cref="ArgumentNullException">task, feasibleMethods or state is null.</exception>
        public IReadOnlyList<Method> OrderMethods(
            CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
        {
            StrategyArguments.Require(task, feasibleMethods, state);
            return feasibleMethods;
        }
    }
}
