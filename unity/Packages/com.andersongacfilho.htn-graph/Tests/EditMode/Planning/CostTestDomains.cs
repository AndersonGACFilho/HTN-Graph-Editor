namespace HtnGraph.Tests.Planning
{
    using HtnGraph.Conditions;
    using HtnGraph.Cost;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>Domains and cost models for the cost-ordered strategy tests: objectives (time, risk).</summary>
    internal static class CostTestDomains
    {
        public static readonly ObjectiveSet TimeAndRisk = new ObjectiveSet(new IObjective[]
        {
            new DeltaObjective("time", "time", 1), new DeltaObjective("risk", "risk", 1),
        });

        public static readonly PreferenceWeights Cautious = PreferenceWeights.Normalize(new[] { 0.2, 0.8 });
        public static readonly PreferenceWeights Aggressive = PreferenceWeights.Normalize(new[] { 0.8, 0.2 });

        public static PrimitiveTask Step(string id, double time, double risk, Constraint precondition = null)
        {
            return new PrimitiveTask(
                id,
                id,
                "test." + id,
                precondition == null ? null : new[] { precondition },
                new[] { new EffectSet(id + " effects", EffectType.PlanOnly, new Effect("time", EffectOperator.Add, time), new Effect("risk", EffectOperator.Add, risk)) });
        }

        public static Method Method(string id, Constraint precondition, params ITask[] subtasks)
        {
            return new Method(id, id, precondition == null ? new Constraint[0] : new[] { precondition }, subtasks);
        }

        public static Constraint Never()
        {
            return Constraint.Named("never", c => c.Is("never", true));
        }

        /// <summary>The worked example: reach_goal with [short_route (2, 3), safe_route (4, 1)].</summary>
        public static CompoundTask ReachGoal()
        {
            var reachGoal = new CompoundTask("reach_goal", "Reach goal");
            reachGoal.AddMethod(Method("reach_goal.short_route", null, Step("cross_hazard", 2, 3)));
            reachGoal.AddMethod(Method("reach_goal.safe_route", null, Step("detour", 4, 1)));
            return reachGoal;
        }

        public static WorldState Start()
        {
            var state = new WorldState();
            state.Set("time", 0);
            state.Set("risk", 0);
            return state;
        }

        public static CostModel Model(ICurrentPreference preference)
        {
            return new CostModel(TimeAndRisk, new WeightedSumScalarizer(), preference);
        }

        public static CostModel Model(PreferenceWeights weights)
        {
            return Model(new FixedPreference(weights));
        }
    }
}
