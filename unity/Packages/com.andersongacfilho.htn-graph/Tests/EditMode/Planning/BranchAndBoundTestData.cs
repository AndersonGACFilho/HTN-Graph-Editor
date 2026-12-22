namespace HtnGraph.Tests.Planning
{
    using HtnGraph.Conditions;
    using HtnGraph.Cost;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>The worked examples of the branch-and-bound mode: objective time on key Time.</summary>
    internal static class BranchAndBoundTestData
    {
        public static readonly ObjectiveSet TimeOnly = new ObjectiveSet(new IObjective[] { new DeltaObjective("time", "Time", 1) });

        public static readonly ObjectiveSet TimeAndCoins = new ObjectiveSet(new IObjective[]
        {
            new DeltaObjective("time", "Time", 1), new DeltaObjective("coins", "Coins", -1),
        });

        public static PrimitiveTask Step(string id, double time, Constraint precondition = null, params Effect[] extra)
        {
            var effects = new Effect[extra.Length + 1];
            effects[0] = new Effect("Time", EffectOperator.Add, time);
            extra.CopyTo(effects, 1);
            return new PrimitiveTask(id, id, "test." + id, precondition == null ? null : new[] { precondition },
                new[] { new EffectSet(id + " effects", EffectType.PlanOnly, effects) });
        }

        public static Method Method(string id, Constraint precondition, params ITask[] subtasks)
        {
            return new Method(id, id, precondition == null ? new Constraint[0] : new[] { precondition }, subtasks);
        }

        /// <summary>Collect with Long = [walk, walk] (3 + 3) and Short = [dash] (2), in the given port order.</summary>
        public static CompoundTask Collect(bool longFirst = true)
        {
            var walk = Step("walk", 3);
            var collect = new CompoundTask("collect", "Collect");
            var longMethod = Method("collect.long", null, walk, walk);
            var shortMethod = Method("collect.short", null, Step("dash", 2));
            collect.AddMethod(longFirst ? longMethod : shortMethod);
            collect.AddMethod(longFirst ? shortMethod : longMethod);
            return collect;
        }

        public static WorldState State(params (string Key, WorldValue Value)[] extra)
        {
            var state = new WorldState();
            state.Set("Time", 0);
            foreach (var (key, value) in extra)
            {
                state.Set(key, value);
            }

            return state;
        }

        public static Planner Planner(ObjectiveSet objectives, int maxExpansions, params CompoundTask[] compounds)
        {
            var model = new CostModel(objectives, new WeightedSumScalarizer(), new FixedPreference(PreferenceWeights.Uniform(objectives.Count)));
            return new Planner(
                new HtnGraph.Domain.Domain("bnb", "Branch and bound", compounds),
                new DepthFirstStrategy(),
                new PlannerOptions(optimalSearch: new OptimalSearchOptions(model, maxExpansions)));
        }

        public static Planner Planner(params CompoundTask[] compounds)
        {
            return Planner(TimeOnly, OptimalSearchOptions.DefaultMaxExpansions, compounds);
        }
    }
}
