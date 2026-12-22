namespace HtnGraph.Tests.Domain
{
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using NUnit.Framework;

    /// <summary>Tests of including one domain into another under qualified IDs and names.</summary>
    public class DomainBuilderIncludeTests
    {
        /// <summary>An included compound gets a qualified ID.</summary>
        [Test]
        public void Include_Compound_QualifiesId()
        {
            Assert.That(Host().TryGetCompound("combat/attack", out _), Is.True);
        }

        /// <summary>An included compound gets a qualified name.</summary>
        [Test]
        public void Include_Compound_QualifiesName()
        {
            Assert.That(Host().GetCompound("combat/attack").Name, Is.EqualTo("Combat/Attack"));
        }

        /// <summary>An included method gets a qualified ID.</summary>
        [Test]
        public void Include_Method_QualifiesId()
        {
            Assert.That(Host().TryGetMethod("combat/attack.fire", out _), Is.True);
        }

        /// <summary>An included method keeps its name.</summary>
        [Test]
        public void Include_Method_KeepsName()
        {
            Assert.That(Host().GetMethod("combat/attack.fire").Name, Is.EqualTo("Fire"));
        }

        /// <summary>An included primitive gets a qualified ID.</summary>
        [Test]
        public void Include_Primitive_QualifiesId()
        {
            Assert.That(Host().TryGetPrimitive("combat/aim", out _), Is.True);
        }

        /// <summary>An included constraint gets a qualified name.</summary>
        [Test]
        public void Include_Constraint_QualifiesName()
        {
            Assert.That(Host().Constraints.Contains("Combat/Can Shoot"), Is.True);
        }

        /// <summary>World state keys are not qualified.</summary>
        [Test]
        public void Include_WorldStateKeys_AreNotQualified()
        {
            var key = Host().Constraints.Get("Combat/Can Shoot").Conditions.Single().Key;

            Assert.That(key, Is.EqualTo("Ammo"));
        }

        /// <summary>Action IDs are not qualified.</summary>
        [Test]
        public void Include_ActionIds_AreNotQualified()
        {
            Assert.That(Host().GetPrimitive("combat/aim").ActionId, Is.EqualTo("demo.aim"));
        }

        /// <summary>A recursive call points to the clone, not to the original.</summary>
        [Test]
        public void Include_RecursiveCompound_PointsToClone()
        {
            var host = Host();

            Assert.That(host.GetMethod("combat/attack.fire").Subtasks.Last(), Is.SameAs(host.GetCompound("combat/attack")));
        }

        /// <summary>A primitive reused in the included domain stays shared in the clone.</summary>
        [Test]
        public void Include_ReusedPrimitive_StaysShared()
        {
            var host = Host();

            Assert.That(host.GetMethod("combat/attack.reload").Subtasks.Last(), Is.SameAs(host.GetPrimitive("combat/aim")));
        }

        /// <summary>Including a domain that included another qualifies again.</summary>
        [Test]
        public void Include_NestedInclude_QualifiesTwice()
        {
            var movement = new DomainBuilder("Movement").Compound("Walk").Method("Step").Action("Step").Do("demo.step").End().End().End().Build();
            var combat = new DomainBuilder("Combat").Include(movement).Build();
            var host = new DomainBuilder("Host").Include(combat).Build();

            Assert.That(host.TryGetCompound("combat/movement/walk", out _), Is.True);
        }

        /// <summary>Including the same domain twice is a no-op.</summary>
        [Test]
        public void Include_SameDomainTwice_IsNoOp()
        {
            var combat = Combat();

            Assert.That(new DomainBuilder("Host").Include(combat).Include(combat).Build().Compounds.Count, Is.EqualTo(1));
        }

        /// <summary>Two different domains with the same ID are reported.</summary>
        [Test]
        public void Include_TwoDomainsSameId_ReportsProblem()
        {
            var builder = new DomainBuilder("Host").Include(Combat()).Include(Combat());

            DomainBuilderTests.AssertProblem(builder, "Two included domains share the ID 'combat'");
        }

        /// <summary>A local method calls an included compound by qualified name.</summary>
        [Test]
        public void Include_CallByQualifiedName_Resolves()
        {
            var builder = new DomainBuilder("Host").Include(Combat());
            builder.Compound("Live").Method("Fight").Call("Combat/Attack");

            Assert.That(builder.Build().GetMethod("live.fight").Subtasks.Single().Id, Is.EqualTo("combat/attack"));
        }

        /// <summary>A local method calls an included compound by qualified ID.</summary>
        [Test]
        public void Include_CallByQualifiedId_Resolves()
        {
            var builder = new DomainBuilder("Host").Include(Combat());
            builder.Compound("Live").Method("Fight").Call("combat/attack");

            Assert.That(builder.Build().GetMethod("live.fight").Subtasks.Single().Id, Is.EqualTo("combat/attack"));
        }

        /// <summary>The included domain is left unchanged.</summary>
        [Test]
        public void Include_Built_LeavesIncludedDomainUnchanged()
        {
            var combat = Combat();
            new DomainBuilder("Host").Include(combat).Build();

            Assert.That(combat.Methods.Select(m => m.Id), Is.EqualTo(new[] { "attack.fire", "attack.reload" }));
        }

        /// <summary>Included compounds come after the local ones.</summary>
        [Test]
        public void Include_Built_PlacesIncludedCompoundsAfterLocal()
        {
            var builder = new DomainBuilder("Host").Include(Combat());
            builder.Compound("Live");

            Assert.That(builder.Build().Compounds.Select(c => c.Id), Is.EqualTo(new[] { "live", "combat/attack" }));
        }

        private static HtnGraph.Domain.Domain Combat()
        {
            return new DomainBuilder("Combat")
                .Compound("Attack").Behavior()
                    .Method("Fire", "attack.fire")
                        .Condition("Can Shoot", c => c.Greater("Ammo", 0))
                        .Action("Aim").Do("demo.aim").End()
                        .Action("Shoot").Do("demo.shoot").Effect("Shoot", EffectType.PlanAndExecute, e => e.Subtract("Ammo", 1)).End()
                        .Call("Attack")
                    .End()
                    .Method("Reload")
                        .Condition("No Ammo", c => c.LessOrEqual("Ammo", 0))
                        .Action("Reload").Do("demo.reload").Effect("Refill", EffectType.PlanAndExecute, e => e.Set("Ammo", 6)).End()
                        .UsePrimitive("Aim")
                    .End()
                .End()
                .Build();
        }

        private static HtnGraph.Domain.Domain Host()
        {
            return new DomainBuilder("Host").Include(Combat()).Build();
        }
    }
}
