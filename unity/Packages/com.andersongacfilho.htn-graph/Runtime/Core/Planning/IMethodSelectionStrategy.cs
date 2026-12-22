namespace HtnGraph.Planning
{
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>Orders the feasible methods of a compound task before the planner explores them.</summary>
    public interface IMethodSelectionStrategy
    {
        /// <summary>Returns the feasible methods in the order the planner must try them.</summary>
        /// <param name="task">Compound task being decomposed.</param>
        /// <param name="feasibleMethods">Methods whose preconditions and invariants hold, in declaration (port) order.</param>
        /// <param name="depth">Decomposition depth of <paramref name="task"/>; 0 for a root task.</param>
        /// <param name="state">Simulated world state at the point of decomposition; read-only.</param>
        /// <returns>A permutation of <paramref name="feasibleMethods"/>.</returns>
        IReadOnlyList<Method> OrderMethods(
            CompoundTask task,
            IReadOnlyList<Method> feasibleMethods,
            int depth,
            IReadOnlyWorldState state);
    }
}
