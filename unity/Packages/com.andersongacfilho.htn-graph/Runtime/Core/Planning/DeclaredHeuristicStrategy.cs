namespace HtnGraph.Planning
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.World;

    /// <summary>Orders feasible methods by scores the designer declares per method id.</summary>
    public sealed class DeclaredHeuristicStrategy : IMethodSelectionStrategy
    {
        /// <summary>Score given to a method without a declared score.</summary>
        public const double UnscoredValue = 0.0;

        private readonly Dictionary<string, MethodScore> _scores;

        /// <summary>Creates the strategy from scores keyed by method id; the dictionary is copied.</summary>
        /// <param name="scores">Scores by method id.</param>
        /// <exception cref="ArgumentNullException"><paramref name="scores"/> or one of its values is null.</exception>
        public DeclaredHeuristicStrategy(IReadOnlyDictionary<string, MethodScore> scores)
        {
            if (scores == null)
            {
                throw new ArgumentNullException(nameof(scores));
            }

            _scores = new Dictionary<string, MethodScore>(StringComparer.Ordinal);
            foreach (var entry in scores)
            {
                _scores.Add(entry.Key, entry.Value ?? throw new ArgumentNullException(nameof(scores), "Score of method '" + entry.Key + "' is null."));
            }

            ScoredMethodIds = _scores.Keys.ToList();
        }

        /// <summary>Ids of the methods that have a declared score.</summary>
        public IReadOnlyCollection<string> ScoredMethodIds { get; }

        /// <summary>Returns the scored ids that match no method of <paramref name="domain"/>, sorted ordinally.</summary>
        /// <param name="domain">The domain to check against.</param>
        /// <returns>The unknown ids.</returns>
        /// <exception cref="ArgumentNullException">domain is null.</exception>
        public IReadOnlyList<string> FindUnknownMethodIds(Domain domain)
        {
            if (domain == null)
            {
                throw new ArgumentNullException(nameof(domain));
            }

            return _scores.Keys.Where(id => !domain.TryGetMethod(id, out _)).OrderBy(id => id, StringComparer.Ordinal).ToList();
        }

        /// <summary>Returns the methods sorted by ascending score, ties in declaration order.</summary>
        /// <param name="task">Compound task being decomposed; ignored.</param>
        /// <param name="feasibleMethods">Methods whose preconditions and invariants hold, in declaration order.</param>
        /// <param name="depth">Decomposition depth; ignored.</param>
        /// <param name="state">Simulated world state, passed to the score delegates.</param>
        /// <returns>A new list in score order.</returns>
        /// <exception cref="ArgumentNullException">task, feasibleMethods or state is null.</exception>
        /// <exception cref="InvalidOperationException">A score is NaN.</exception>
        public IReadOnlyList<Method> OrderMethods(
            CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
        {
            StrategyArguments.Require(task, feasibleMethods, state);
            var scores = new double[feasibleMethods.Count];
            for (var i = 0; i < scores.Length; i++)
            {
                var method = feasibleMethods[i];
                var score = _scores.TryGetValue(method.Id, out var declared) ? declared(state) : UnscoredValue;
                if (double.IsNaN(score))
                {
                    throw new InvalidOperationException("Score of method '" + method.Id + "' is NaN.");
                }

                scores[i] = score;
            }

            return Enumerable.Range(0, scores.Length)
                .OrderBy(index => scores[index])
                .Select(index => feasibleMethods[index])
                .ToList();
        }
    }
}
