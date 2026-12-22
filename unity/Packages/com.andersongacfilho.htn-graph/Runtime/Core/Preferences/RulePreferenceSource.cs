namespace HtnGraph.Preferences
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Cost;

    /// <summary>First matching rule in declaration order wins; the fallback applies when none matches.</summary>
    [PreferenceSource("Rules")]
    public sealed class RulePreferenceSource : IPreferenceSource
    {
        /// <summary>Creates the source.</summary>
        /// <param name="name">Display name of the source.</param>
        /// <param name="rules">Rules in priority order.</param>
        /// <param name="fallback">Profile used when no rule matches.</param>
        /// <exception cref="ArgumentNullException">rules, a rule or fallback is null.</exception>
        /// <exception cref="ArgumentException">Two rules share a name.</exception>
        public RulePreferenceSource(string name, IReadOnlyList<PreferenceRule> rules, PreferenceProfile fallback)
        {
            Name = string.IsNullOrWhiteSpace(name) ? "Rules" : name;
            Rules = (rules ?? throw new ArgumentNullException(nameof(rules))).ToArray();
            if (Rules.Any(rule => rule == null))
            {
                throw new ArgumentNullException(nameof(rules), "A rule is null");
            }

            var repeated = Rules.GroupBy(rule => rule.Name, StringComparer.Ordinal).Where(group => group.Count() > 1)
                .Select(group => group.Key).OrderBy(n => n, StringComparer.Ordinal).ToList();
            if (repeated.Count > 0)
            {
                throw new ArgumentException("Rule names must be unique; repeated: " + string.Join(", ", repeated) + ".", nameof(rules));
            }

            Fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
        }

        /// <inheritdoc/>
        public string Name { get; }

        /// <summary>Rules in priority order.</summary>
        public IReadOnlyList<PreferenceRule> Rules { get; }

        /// <summary>Profile used when no rule matches.</summary>
        public PreferenceProfile Fallback { get; }

        /// <inheritdoc/>
        public void Validate(ObjectiveSet objectives)
        {
            foreach (var rule in Rules)
            {
                rule.Profile.Resolve(objectives);
            }

            Fallback.Resolve(objectives);
        }

        /// <inheritdoc/>
        public PreferenceDecision Evaluate(PreferenceContext context, ObjectiveSet objectives)
        {
            foreach (var rule in Rules)
            {
                if (rule.Matches(context))
                {
                    return new PreferenceDecision(rule.Profile.Resolve(objectives), "rule '" + rule.Name + "'");
                }
            }

            return new PreferenceDecision(Fallback.Resolve(objectives), "fallback '" + Fallback.Name + "'");
        }
    }
}
