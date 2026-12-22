namespace HtnGraph.Tests.Hddl
{
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Execution;
    using HtnGraph.World;

    /// <summary>Domains for the HDDL tests.</summary>
    internal static class HddlTestDomains
    {
        /// <summary>The guideline's builder example (rule 11).</summary>
        public static Domain Guideline()
        {
            var builder = new DomainBuilder("MyDomain");
            var getC = builder.Compound("Get C", "get_c");
            getC.Method("Já tem A e B", "get_c.has_a_and_b")
                .Condition("Has A and B", c => c.Is("HasA", true).Is("HasB", true))
                .Condition("Has NOT C", c => c.Is("HasC", false))
                .Action("Get C", "acquire_c").Do(context => TaskStatus.Success).Effect("Has C", EffectType.PlanOnly, e => e.Set("HasC", true));
            getC.Method("Pegar A e B", "get_c.fetch_a_and_b")
                .Condition("Has NOT A nor B", c => c.Is("HasA", false).Is("HasB", false))
                .Action("Get A", "acquire_a").Do(context => TaskStatus.Success).Effect("Has A", EffectType.PlanOnly, e => e.Set("HasA", true)).End()
                .Action("Get B", "acquire_b").Do(context => TaskStatus.Success).Effect("Has B", EffectType.PlanOnly, e => e.Set("HasB", true));
            return builder.Build();
        }

        /// <summary>One compound "work" whose method "work.go" has the given precondition, invariant and effects.</summary>
        public static Domain Single(Constraint precondition = null, Constraint invariant = null, EffectSet effects = null, bool behavior = false, bool withSubtask = true)
        {
            var work = new CompoundTask("work", "work", behavior);
            var step = new PrimitiveTask("step", "step", "test.step", null, effects == null ? null : new[] { effects });
            work.AddMethod(new Method(
                "work.go",
                "work.go",
                precondition == null ? new Constraint[0] : new[] { precondition },
                withSubtask ? new ITask[] { step } : new ITask[0],
                invariant == null ? null : new[] { invariant }));
            return new Domain("work", "work", new[] { work });
        }

        /// <summary>A domain with every data form: Behavior tag, display names, numeric and string conditions, invariants, both effect types, arithmetic, Not and non-boolean effects with defaults, bound and unbound actions.</summary>
        public static Domain Rich()
        {
            var shoot = new PrimitiveTask(
                "shoot",
                "Shoot",
                "demo.shoot",
                new[] { new Constraint("Has target", new Condition("Target", ConditionOperator.NotEqual, WorldValue.FromString("none"))) },
                new[]
                {
                    new EffectSet("Spend", EffectType.PlanAndExecute, new Effect("Ammo", EffectOperator.Add, -1, 10)),
                    new EffectSet(
                        "Mark",
                        EffectType.PlanOnly,
                        new Effect("IsReady", EffectOperator.Set, false),
                        new Effect("Lit", EffectOperator.Not),
                        new Effect("Score", EffectOperator.Set, 1.5),
                        new Effect("Label", EffectOperator.Set, "hit")),
                });
            var sleep = new PrimitiveTask("sleep", "Sleep", null, null, new[] { new EffectSet("Rested", EffectType.PlanOnly, new Effect("IsReady", EffectOperator.Set, true)) });
            var rest = new CompoundTask("rest", "Rest");
            rest.AddMethod(new Method("rest.sleep", "Sleep a while", new Constraint[0], new ITask[] { sleep }));
            var patrol = new CompoundTask("patrol", "Patrol Area", true);
            patrol.AddMethod(new Method(
                "patrol.armed",
                "Armed patrol",
                new[]
                {
                    new Constraint("Armed", new Condition("Ammo", ConditionOperator.Greater, 0)),
                    new Constraint("Ready", new Condition("IsReady", ConditionOperator.Equal, true)),
                },
                new ITask[] { shoot, rest },
                new[] { new Constraint("Calm", new Condition("Alarm", ConditionOperator.Equal, false)) }));
            patrol.AddMethod(new Method("patrol.idle", "Idle", new Constraint[0], new ITask[] { rest }));
            return new Domain("rich", "Rich", new[] { patrol, rest });
        }
    }
}
