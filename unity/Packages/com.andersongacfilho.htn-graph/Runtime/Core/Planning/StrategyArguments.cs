namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>Argument checks shared by the built-in method selection strategies.</summary>
    internal static class StrategyArguments
    {
        public static void Require(CompoundTask task, IReadOnlyList<Method> feasibleMethods, IReadOnlyWorldState state)
        {
            if (task == null)
            {
                throw new ArgumentNullException(nameof(task));
            }

            if (feasibleMethods == null)
            {
                throw new ArgumentNullException(nameof(feasibleMethods));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }
        }
    }
}
