namespace HtnGraph.Tests.Domain
{
    using System;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the builder with free logic (#59).</summary>
    public class FreeLogicBuilderTests
    {
        /// <summary>A class precondition is opaque.</summary>
        [Test]
        public void Condition_ConstraintClass_AddsOpaquePrecondition()
        {
            Assert.That(Method(m => m.Condition(new LowHealth())).Preconditions[0].IsOpaque, Is.True);
        }

        /// <summary>A class invariant is opaque.</summary>
        [Test]
        public void Invariant_ConstraintClass_AddsOpaqueInvariant()
        {
            Assert.That(Method(m => m.Invariant(new LowHealth())).Invariants[0].IsOpaque, Is.True);
        }

        /// <summary>A class primitive precondition is opaque.</summary>
        [Test]
        public void PrimitiveCondition_ConstraintClass_AddsOpaquePrecondition()
        {
            Assert.That(Primitive(p => p.Condition(new LowHealth())).Preconditions[0].IsOpaque, Is.True);
        }

        /// <summary>A class effect is opaque.</summary>
        [Test]
        public void Effect_EffectClass_AddsOpaqueEffectSet()
        {
            Assert.That(Primitive(p => p.Effect(new Heal())).Effects[0].IsOpaque, Is.True);
        }

        /// <summary>Null is rejected at once.</summary>
        [Test]
        public void Condition_NullConstraintClass_ThrowsArgumentNullException()
        {
            var builder = new DomainBuilder("Npc").Compound("work").Method("go");

            Assert.Throws<ArgumentNullException>(() => builder.Condition((ConstraintBase)null));
        }

        /// <summary>A registered custom constraint resolves by name.</summary>
        [Test]
        public void Condition_RegisteredCustomByName_Resolves()
        {
            var builder = new DomainBuilder("Npc").AddConstraint(Constraint.Custom("Has A or B", s => true));
            builder.Compound("work").Method("go").Condition("Has A or B").Action("step").Do(context => TaskStatus.Success);

            Assert.That(builder.Build().Methods[0].Preconditions[0].IsOpaque, Is.True);
        }

        /// <summary>Include qualifies the name.</summary>
        [Test]
        public void Include_CustomConstraint_QualifiesName()
        {
            Assert.That(Included().Name, Is.EqualTo("Combat/Has A or B"));
        }

        /// <summary>Include keeps the origin.</summary>
        [Test]
        public void Include_CustomConstraint_KeepsOrigin()
        {
            Assert.That(Included().Origin, Is.EqualTo(Combat().Constraints.Get("Has A or B").Origin));
        }

        /// <summary>The clone evaluates like the original.</summary>
        [Test]
        public void Include_CustomConstraint_KeepsLogic()
        {
            var state = new WorldState();
            state.Set("HasB", true);

            Assert.That(Included().IsSatisfied(state), Is.True);
        }

        private static readonly Constraint HasAOrB = Constraint.Custom(
            "Has A or B",
            s => (s.TryGetValue("HasA", out var a) && a.Equals(WorldValue.FromBool(true))) || (s.TryGetValue("HasB", out var b) && b.Equals(WorldValue.FromBool(true))));

        private static HtnGraph.Domain.Domain Combat()
        {
            var builder = new DomainBuilder("Combat");
            builder.Compound("fight").Method("swing").Condition(HasAOrB).Action("hit").Do(context => TaskStatus.Success);
            return builder.Build();
        }

        private static Constraint Included()
        {
            var builder = new DomainBuilder("Npc").Include(Combat());
            builder.Compound("work").Method("go").Action("step").Do(context => TaskStatus.Success);
            return builder.Build().Constraints.Get("Combat/Has A or B");
        }

        private static Method Method(Action<MethodBuilder> configure)
        {
            var builder = new DomainBuilder("Npc");
            var method = builder.Compound("work").Method("go");
            configure(method);
            method.Action("step").Do(context => TaskStatus.Success);
            return builder.Build().Methods[0];
        }

        private static PrimitiveTask Primitive(Action<PrimitiveBuilder> configure)
        {
            var builder = new DomainBuilder("Npc");
            var primitive = builder.Compound("work").Method("go").Action("step").Do(context => TaskStatus.Success);
            configure(primitive);
            return builder.Build().Primitives.First();
        }
    }
}
