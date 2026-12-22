namespace HtnGraph.Tests.Domain
{
    using System;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using NUnit.Framework;

    /// <summary>Tests of the domain builder: derived IDs, duplicates, problems and single use.</summary>
    public class DomainBuilderTests
    {
        /// <summary>The guideline example derives the domain ID from its name.</summary>
        [Test]
        public void Build_GuidelineExample_DerivesDomainId()
        {
            Assert.That(GuidelineExample().Id, Is.EqualTo("mydomain"));
        }

        /// <summary>The compound ID is derived from its name.</summary>
        [Test]
        public void Build_GuidelineExample_DerivesCompoundId()
        {
            Assert.That(GuidelineExample().Compounds.Single().Id, Is.EqualTo("get_c"));
        }

        /// <summary>Method IDs are the compound ID plus the derived method segment.</summary>
        [Test]
        public void Build_GuidelineExample_DerivesMethodIdsFromCompound()
        {
            var ids = GuidelineExample().Methods.Select(method => method.Id);

            Assert.That(ids, Is.EqualTo(new[] { "get_c.ja_tem_a_e_b", "get_c.pegar_a_e_b" }));
        }

        /// <summary>The compound "Get C" and the primitive "Get C" share the ID get_c.</summary>
        [Test]
        public void Build_GuidelineExample_CompoundAndPrimitiveShareId()
        {
            Assert.That(GuidelineExample().Primitives.Select(p => p.Id), Is.EqualTo(new[] { "get_c", "get_a", "get_b" }));
        }

        /// <summary>Explicit IDs are used as given.</summary>
        [Test]
        public void Build_ExplicitIds_UsesThem()
        {
            var domain = new DomainBuilder("Combat", "combat_ai")
                .Compound("Attack", "strike").Method("Fire", "strike.fire").End().End()
                .Build();

            Assert.That(domain.Methods.Single().Id, Is.EqualTo("strike.fire"));
        }

        /// <summary>A name that yields no ID is reported.</summary>
        [Test]
        public void Build_NameWithoutDerivableId_ReportsProblem()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("2nd Attack");

            AssertProblem(builder, "Cannot derive an ID from compound name '2nd Attack'; pass an explicit id");
        }

        /// <summary>Two compounds with the same ID are reported.</summary>
        [Test]
        public void Build_TwoCompoundsSameId_ReportsProblem()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack");
            builder.Compound("attack!");

            AssertProblem(builder, "Compound ID 'attack' is declared twice");
        }

        /// <summary>Two methods with the same ID are reported.</summary>
        [Test]
        public void Build_TwoMethodsSameId_ReportsProblem()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").End().Method("fire!");

            AssertProblem(builder, "Method ID 'attack.fire' is declared twice");
        }

        /// <summary>Declaring the same primitive twice with Action is reported.</summary>
        [Test]
        public void Build_ActionDeclaredTwice_ReportsProblem()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Action("Aim").End().Action("Aim");

            AssertProblem(builder, "Primitive 'aim' is declared twice; use UsePrimitive to reuse it");
        }

        /// <summary>Three problems are listed in one exception.</summary>
        [Test]
        public void Build_ThreeProblems_ListsAllThree()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Call("Defend").Condition("Ready");
            builder.Compound("Attack");

            Assert.That(
                () => builder.Build(),
                Throws.TypeOf<DomainDefinitionException>().With.Property("Problems").EquivalentTo(new[]
                {
                    "Compound ID 'attack' is declared twice",
                    "Method 'attack.fire' calls unknown compound 'Defend'",
                    "Method 'attack.fire' references unknown constraint 'Ready'",
                }));
        }

        /// <summary>A builder builds once.</summary>
        [Test]
        public void Build_Twice_ThrowsInvalidOperationException()
        {
            var builder = new DomainBuilder("D");
            builder.Build();

            Assert.That(
                () => builder.Build(),
                Throws.InvalidOperationException.With.Message.EqualTo("The builder has already built its domain"));
        }

        /// <summary>Declaring after Build fails.</summary>
        [Test]
        public void Compound_AfterBuild_ThrowsInvalidOperationException()
        {
            var builder = new DomainBuilder("D");
            builder.Build();

            Assert.Throws<InvalidOperationException>(() => builder.Compound("Attack"));
        }

        /// <summary>A missing End changes nothing: declarations are registered when made.</summary>
        [Test]
        public void Build_MissingEnd_StillRegistersDeclarations()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Action("Aim");
            builder.Compound("Defend");

            Assert.That(builder.Build().Compounds.Select(c => c.Id), Is.EqualTo(new[] { "attack", "defend" }));
        }

        /// <summary>Behavior tags the compound.</summary>
        [Test]
        public void Behavior_Called_TagsCompound()
        {
            var domain = new DomainBuilder("D").Compound("Attack").Behavior().End().Build();

            Assert.That(domain.Compounds.Single().IsBehavior, Is.True);
        }

        internal static void AssertProblem(DomainBuilder builder, string problem)
        {
            Assert.That(
                () => builder.Build(),
                Throws.TypeOf<DomainDefinitionException>().With.Property("Problems").Contains(problem));
        }

        private static HtnGraph.Domain.Domain GuidelineExample()
        {
            var hasAandB = Constraint.Named("Has A and B", c => c.Is("HasA", true).Is("HasB", true));
            var hasNotC = Constraint.Named("Has NOT C", c => c.Is("HasC", false));
            var hasNotAnorB = Constraint.Named("Has NOT A nor B", c => c.Is("HasA", false).Is("HasB", false));
            var gainA = EffectSet.Named("Has A", EffectType.PlanAndExecute, e => e.Set("HasA", true));
            var gainB = EffectSet.Named("Has B", EffectType.PlanAndExecute, e => e.Set("HasB", true));
            var gainC = EffectSet.Named("Has C", EffectType.PlanAndExecute, e => e.Set("HasC", true));
            return new DomainBuilder("MyDomain")
                .Compound("Get C")
                    .Method("Já tem A e B")
                        .Condition(hasAandB)
                        .Condition(hasNotC)
                        .Action("Get C").Do("demo.get_c").Effect(gainC).End()
                    .End()
                    .Method("Pegar A e B")
                        .Condition(hasNotAnorB)
                        .Action("Get A").Do("demo.get_a").Effect(gainA).End()
                        .Action("Get B").Do("demo.get_b").Effect(gainB).End()
                    .End()
                .End()
                .Build();
        }
    }
}
