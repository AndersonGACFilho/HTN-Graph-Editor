namespace HtnGraph.Tests.Domain
{
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of free logic inside the task model (#59).</summary>
    public class FreeLogicDomainTests
    {
        /// <summary>A PlanAndExecute custom set applies at execution.</summary>
        [Test]
        public void ApplyExecutionEffects_PlanAndExecuteCustom_IsApplied()
        {
            var state = new WorldState();
            Primitive(EffectType.PlanAndExecute).ApplyExecutionEffects(state);

            Assert.That(state.ContainsKey("done"), Is.True);
        }

        /// <summary>A PlanOnly custom set does not.</summary>
        [Test]
        public void ApplyExecutionEffects_PlanOnlyCustom_IsSkipped()
        {
            var state = new WorldState();
            Primitive(EffectType.PlanOnly).ApplyExecutionEffects(state);

            Assert.That(state.ContainsKey("done"), Is.False);
        }

        /// <summary>A failing custom invariant makes the method infeasible.</summary>
        [Test]
        public void IsFeasible_FailingCustomInvariant_IsFalse()
        {
            var method = new Method("work.go", "go", new Constraint[0], new ITask[] { Primitive(EffectType.PlanOnly) }, new[] { Constraint.Custom("Never", s => false) });

            Assert.That(method.IsFeasible(new WorldState()), Is.False);
        }

        /// <summary>Two equal class instances in two methods are one library entry.</summary>
        [Test]
        public void Constructor_SameClassInTwoMethods_KeepsOneConstraint()
        {
            var domain = Domain(Constraint.FromClass(new LowHealth()), Constraint.FromClass(new LowHealth()));

            Assert.That(domain.Constraints.Count, Is.EqualTo(1));
        }

        /// <summary>Two capturing lambdas under one name conflict.</summary>
        [Test]
        public void Constructor_TwoCapturingLambdasSameName_ThrowsDomainDefinitionException()
        {
            Assert.That(() => Domain(Below(20), Below(50)), Throws.TypeOf<DomainDefinitionException>().With.Message.Contains("Two different constraints named 'Health Below'"));
        }

        private static PrimitiveTask Primitive(EffectType type)
        {
            return new PrimitiveTask("step", "step", "test.step", null, new[] { EffectSet.Custom("Done", type, s => s.Set("done", true)) });
        }

        private static Constraint Below(double threshold)
        {
            return Constraint.Custom("Health Below", s => s.TryGetValue("Health", out var health) && health.ToDouble() < threshold);
        }

        private static HtnGraph.Domain.Domain Domain(Constraint first, Constraint second)
        {
            var step = new PrimitiveTask("step", "step", "test.step");
            var work = new CompoundTask("work", "work");
            work.AddMethod(new Method("work.a", "a", new[] { first }, new ITask[] { step }));
            work.AddMethod(new Method("work.b", "b", new[] { second }, new ITask[] { step }));
            return new HtnGraph.Domain.Domain("d", "d", new[] { work });
        }
    }
}
