namespace HtnGraph.Unity
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using UnityEngine;

    /// <summary>Declared heuristic with a constant score per method id.</summary>
    [Serializable]
    public sealed class DeclaredHeuristicOption : MethodSelectionOption
    {
        [SerializeField]
        private List<MethodScoreEntry> _scores = new List<MethodScoreEntry>();

        /// <inheritdoc/>
        public override IMethodSelectionStrategy CreateStrategy(int agentSeed)
        {
            return new DeclaredHeuristicStrategy(Scores(true));
        }

        /// <summary>Method ids of the scores that the domain does not declare.</summary>
        /// <param name="domain">The agent's domain.</param>
        /// <returns>The unknown ids.</returns>
        internal IReadOnlyList<string> FindUnknownMethodIds(Domain domain)
        {
            return new DeclaredHeuristicStrategy(Scores(false)).FindUnknownMethodIds(domain);
        }

        private Dictionary<string, MethodScore> Scores(bool warn)
        {
            var scores = new Dictionary<string, MethodScore>(StringComparer.Ordinal);
            foreach (var entry in _scores)
            {
                if (string.IsNullOrEmpty(entry.MethodId))
                {
                    continue;
                }

                if (warn && scores.ContainsKey(entry.MethodId))
                {
                    Debug.LogWarning("[HTN] Method '" + entry.MethodId + "' is scored twice; the last score is used.");
                }

                scores[entry.MethodId] = MethodScores.Constant(entry.Score);
            }

            return scores;
        }
    }
}
