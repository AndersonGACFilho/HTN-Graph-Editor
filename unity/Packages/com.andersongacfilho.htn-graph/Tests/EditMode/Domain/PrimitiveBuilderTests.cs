namespace HtnGraph.Tests.Domain
{
    using System;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using NUnit.Framework;

    /// <summary>Tests of the primitive builder: action, preconditions and effects.</summary>
    public class PrimitiveBuilderTests
    {
        /// <summary>Do binds the action ID.</summary>
        [Test]
        public void Do_ActionId_BindsAction()
        {
            Assert.That(Build(p => p.Do("demo.aim")).ActionId, Is.EqualTo("demo.aim"));
        }

        /// <summary>A second Do fails.</summary>
        [Test]
        public void Do_CalledTwice_ThrowsInvalidOperationException()
        {
            var primitive = new DomainBuilder("D").Compound("Attack").Method("Fire").Action("Aim").Do("demo.aim");

            Assert.That(
                () => primitive.Do("demo.other"),
                Throws.InvalidOperationException.With.Message.EqualTo("Primitive 'Aim' already has an action"));
        }

        /// <summary>Without Do, the primitive has no action.</summary>
        [Test]
        public void Build_NoDo_LeavesActionIdNull()
        {
            Assert.That(Build(p => { }).ActionId, Is.Null);
        }

        /// <summary>An effect set object is added as given.</summary>
        [Test]
        public void Effect_EffectSetObject_AddsEffect()
        {
            var effect = EffectSet.Named("Shoot", EffectType.PlanOnly, e => e.Subtract("Ammo", 1));

            Assert.That(Build(p => p.Effect(effect)).Effects.Single(), Is.SameAs(effect));
        }

        /// <summary>An effect set registered by name resolves.</summary>
        [Test]
        public void Effect_RegisteredName_ResolvesFromLibrary()
        {
            var effect = EffectSet.Named("Shoot", EffectType.PlanOnly, e => e.Subtract("Ammo", 1));
            var builder = new DomainBuilder("D").AddEffectSet(effect);
            builder.Compound("Attack").Method("Fire").Action("Shoot").Effect("Shoot");

            Assert.That(builder.Build().GetPrimitive("shoot").Effects.Single(), Is.SameAs(effect));
        }

        /// <summary>An inline effect set uses the given type.</summary>
        [Test]
        public void Effect_InlineDefinition_UsesGivenType()
        {
            var primitive = Build(p => p.Effect("Refill", EffectType.PlanAndExecute, e => e.Set("Ammo", 6)));

            Assert.That(primitive.Effects.Single().Type, Is.EqualTo(EffectType.PlanAndExecute));
        }

        /// <summary>An unknown effect set name is reported.</summary>
        [Test]
        public void Effect_UnknownName_ReportsProblem()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Action("Shoot").Effect("Missing");

            DomainBuilderTests.AssertProblem(builder, "Primitive 'shoot' references unknown effect set 'Missing'");
        }

        /// <summary>An inline precondition is added.</summary>
        [Test]
        public void Condition_InlineDefinition_AddsPrecondition()
        {
            var primitive = Build(p => p.Condition("Has Ammo", c => c.Greater("Ammo", 0)));

            Assert.That(primitive.Preconditions.Single().Name, Is.EqualTo("Has Ammo"));
        }

        private static PrimitiveTask Build(Action<PrimitiveBuilder> declare)
        {
            var builder = new DomainBuilder("D");
            declare(builder.Compound("Attack").Method("Fire").Action("Shoot"));
            return builder.Build().GetPrimitive("shoot");
        }
    }
}
