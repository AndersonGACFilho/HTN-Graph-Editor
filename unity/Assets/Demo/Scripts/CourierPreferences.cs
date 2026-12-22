namespace HtnGraph.Demo
{
    using System.Collections.Generic;
    using HtnGraph.Conditions;
    using HtnGraph.Preferences;

    /// <summary>Preference setups of the two courier robots.</summary>
    public static class CourierPreferences
    {
        /// <summary>Fixed profile {time: 3, risk: 1}.</summary>
        /// <returns>A new source.</returns>
        public static IPreferenceSource Aggressive()
        {
            return new FixedProfileSource(Profile("Aggressive", ("time", 3), ("risk", 1)));
        }

        /// <summary>Rules: battery below 30 → {risk: 4, battery: 2, time: 1}; danger signal at least 0.5 → {risk: 5, time: 1}; fallback {risk: 3, time: 1}.</summary>
        /// <returns>A new source.</returns>
        public static IPreferenceSource Cautious()
        {
            var rules = new[]
            {
                new PreferenceRule(
                    "Low battery",
                    new[] { new Condition(CourierFacts.Battery, ConditionOperator.Less, CourierFacts.LowBatteryLevel) },
                    new SignalCondition[0],
                    Profile("Low battery", ("risk", 4), ("battery", 2), ("time", 1))),
                new PreferenceRule(
                    "Danger",
                    new Condition[0],
                    new[] { new SignalCondition(CourierFacts.DangerSignal, ConditionOperator.GreaterOrEqual, 0.5) },
                    Profile("Danger", ("risk", 5), ("time", 1))),
            };
            return new RulePreferenceSource("Cautious", rules, Profile("Cautious", ("risk", 3), ("time", 1)));
        }

        private static PreferenceProfile Profile(string name, params (string Objective, double Weight)[] weights)
        {
            var map = new Dictionary<string, double>(System.StringComparer.Ordinal);
            foreach (var (objective, weight) in weights)
            {
                map[objective] = weight;
            }

            return new PreferenceProfile(name, map);
        }
    }
}
