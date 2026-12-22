namespace HtnGraph.Tests.Preferences
{
    using System.Collections.Generic;
    using HtnGraph.Conditions;
    using HtnGraph.Cost;
    using HtnGraph.Preferences;
    using HtnGraph.World;

    /// <summary>Objectives (time, risk, energy) and profiles for the preference tests.</summary>
    internal static class PreferenceTestData
    {
        public static readonly ObjectiveSet Objectives = new ObjectiveSet(new IObjective[]
        {
            new DeltaObjective("time", "elapsed", 1), new DeltaObjective("risk", "danger", 1), new DeltaObjective("energy", "battery", -1),
        });

        public static readonly PreferenceProfile Cautious = Profile("Cautious", ("risk", 3), ("time", 1));
        public static readonly PreferenceProfile Aggressive = Profile("Aggressive", ("time", 3), ("risk", 1));
        public static readonly PreferenceProfile Balanced = Profile("Balanced", ("time", 1), ("risk", 1), ("energy", 1));

        public static PreferenceProfile Profile(string name, params (string Objective, double Weight)[] weights)
        {
            var map = new Dictionary<string, double>();
            foreach (var (objective, weight) in weights)
            {
                map.Add(objective, weight);
            }

            return new PreferenceProfile(name, map);
        }

        public static PreferenceRule HurtRule(string name, PreferenceProfile profile)
        {
            return new PreferenceRule(name, new[] { new Condition("health", ConditionOperator.Less, WorldValue.FromInt(30)) }, null, profile);
        }

        public static PreferenceContext Context(WorldState blackboard, ExternalSignals signals = null)
        {
            return new PreferenceContext(blackboard, signals ?? new ExternalSignals());
        }

        public static WorldState State(params (string Key, WorldValue Value)[] entries)
        {
            var state = new WorldState();
            foreach (var (key, value) in entries)
            {
                state.Set(key, value);
            }

            return state;
        }
    }
}
