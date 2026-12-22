namespace HtnGraph.Tests.Hddl
{
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Execution;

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
    }
}
