namespace HtnGraph.Preferences
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;

    /// <summary>A profile applied when all of its fact and signal conditions hold.</summary>
    public sealed class PreferenceRule
    {
        /// <summary>Creates a rule.</summary>
        /// <param name="name">The rule name.</param>
        /// <param name="facts">Conditions on the blackboard; null for none.</param>
        /// <param name="signals">Conditions on external signals; null for none.</param>
        /// <param name="profile">The profile applied when the rule matches.</param>
        /// <exception cref="ArgumentException">The name is blank.</exception>
        /// <exception cref="ArgumentNullException">profile or a condition is null.</exception>
        public PreferenceRule(string name, IReadOnlyList<Condition> facts, IReadOnlyList<SignalCondition> signals, PreferenceProfile profile)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("A preference rule requires a name.", nameof(name));
            }

            Name = name;
            Facts = (facts ?? Array.Empty<Condition>()).ToArray();
            Signals = (signals ?? Array.Empty<SignalCondition>()).ToArray();
            if (Facts.Any(fact => fact == null) || Signals.Any(signal => signal == null))
            {
                throw new ArgumentNullException(nameof(facts), "A condition is null");
            }

            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
        }

        /// <summary>The rule name.</summary>
        public string Name { get; }

        /// <summary>Conditions on the blackboard.</summary>
        public IReadOnlyList<Condition> Facts { get; }

        /// <summary>Conditions on external signals.</summary>
        public IReadOnlyList<SignalCondition> Signals { get; }

        /// <summary>The profile applied when the rule matches.</summary>
        public PreferenceProfile Profile { get; }

        /// <summary>Whether every fact and signal condition holds in the context; a rule without conditions always matches.</summary>
        /// <param name="context">The context.</param>
        /// <returns>Whether the rule matches.</returns>
        /// <exception cref="HtnGraph.WorldValueException">A fact condition cannot compare the value it finds.</exception>
        public bool Matches(PreferenceContext context)
        {
            foreach (var fact in Facts)
            {
                if (context.Blackboard == null || !fact.IsSatisfied(context.Blackboard))
                {
                    return false;
                }
            }

            foreach (var signal in Signals)
            {
                if (!signal.IsSatisfied(context.Signals))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
