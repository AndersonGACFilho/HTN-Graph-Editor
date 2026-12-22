namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>
    /// Orders the methods uniformly at random from a generator owned by one agent; never share an
    /// instance between agents, or one agent's draws change the other's orders.
    /// </summary>
    public sealed class RandomStrategy : IMethodSelectionStrategy
    {
        private readonly Random _random;

        /// <summary>Creates a strategy whose order is reproducible from <paramref name="seed"/>.</summary>
        /// <param name="seed">Seed of the generator.</param>
        public RandomStrategy(int seed)
        {
            _random = new Random(seed);
        }

        /// <summary>Creates a strategy that draws from <paramref name="random"/>, which it does not share.</summary>
        /// <param name="random">The generator; draw from it nowhere else to keep orders reproducible.</param>
        /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
        public RandomStrategy(Random random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        /// <summary>Returns the methods sorted by one uniform draw each, ties kept in declaration order.</summary>
        /// <param name="task">Compound task being decomposed; ignored.</param>
        /// <param name="feasibleMethods">Methods whose preconditions and invariants hold, in declaration order.</param>
        /// <param name="depth">Decomposition depth; ignored.</param>
        /// <param name="state">Simulated world state; ignored.</param>
        /// <returns>A new list with the same methods in random order.</returns>
        /// <exception cref="ArgumentNullException">task, feasibleMethods or state is null.</exception>
        public IReadOnlyList<Method> OrderMethods(
            CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
        {
            StrategyArguments.Require(task, feasibleMethods, state);
            var scores = new double[feasibleMethods.Count];
            for (var i = 0; i < scores.Length; i++)
            {
                scores[i] = _random.NextDouble();
            }

            return Enumerable.Range(0, scores.Length)
                .OrderBy(index => scores[index])
                .Select(index => feasibleMethods[index])
                .ToList();
        }
    }
}
