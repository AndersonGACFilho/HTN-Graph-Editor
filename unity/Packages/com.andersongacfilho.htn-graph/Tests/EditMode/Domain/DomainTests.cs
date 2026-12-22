namespace HtnGraph.Tests.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using NUnit.Framework;

    /// <summary>
    /// Tests of domain construction: discovery order, duplicate and conflict problems, freezing and
    /// lookups. The file also proves that "Domain" names the type here, with the using directives
    /// inside the namespace block.
    /// </summary>
    public class DomainTests
    {
        private static readonly Constraint HasAmmo = Constraint.Named("Has Ammo", c => c.Greater("Ammo", 0));
        private static readonly Constraint HasNoAmmo = Constraint.Named("Has No Ammo", c => c.LessOrEqual("Ammo", 0));

        /// <summary>The recursive example builds with one compound and three primitives.</summary>
        [Test]
        public void Constructor_RecursiveCompound_Builds()
        {
            Domain domain = RecursiveCombat(out _);

            Assert.That(Ids(domain.Primitives), Is.EqualTo(new[] { "aim", "shoot", "reload" }));
        }

        /// <summary>A nested compound is appended after the declared ones.</summary>
        [Test]
        public void Compounds_NestedCompound_AppendedAfterDeclared()
        {
            var inner = new CompoundTask("inner", "Inner");
            inner.AddMethod(Method("inner.go", new PrimitiveTask("step", "Step", null)));
            var root = new CompoundTask("root", "Root");
            root.AddMethod(Method("root.go", inner));
            var other = new CompoundTask("other", "Other");

            var domain = new Domain("d", "D", new[] { root, other });

            Assert.That(Ids(domain.Compounds), Is.EqualTo(new[] { "root", "other", "inner" }));
        }

        /// <summary>A primitive reused by two methods is listed once.</summary>
        [Test]
        public void Primitives_ReusedPrimitive_ListedOnce()
        {
            var step = new PrimitiveTask("step", "Step", null);
            var root = new CompoundTask("root", "Root");
            root.AddMethod(Method("root.a", step, step));
            root.AddMethod(Method("root.b", step));

            Assert.That(Ids(new Domain("d", "D", new[] { root }).Primitives), Is.EqualTo(new[] { "step" }));
        }

        /// <summary>Primitives are discovered compound by compound, method by method, port by port.</summary>
        [Test]
        public void Primitives_DiscoveryOrder_FollowsPorts()
        {
            var inner = new CompoundTask("inner", "Inner");
            inner.AddMethod(Method("inner.go", new PrimitiveTask("third", "Third", null)));
            var root = new CompoundTask("root", "Root");
            root.AddMethod(Method("root.a", new PrimitiveTask("first", "First", null), inner));
            root.AddMethod(Method("root.b", new PrimitiveTask("second", "Second", null)));

            Assert.That(Ids(new Domain("d", "D", new[] { root }).Primitives), Is.EqualTo(new[] { "first", "second", "third" }));
        }

        /// <summary>Methods are listed compound by compound.</summary>
        [Test]
        public void Methods_TwoCompounds_ListedCompoundByCompound()
        {
            var first = new CompoundTask("first", "First");
            first.AddMethod(Method("first.a"));
            first.AddMethod(Method("first.b"));
            var second = new CompoundTask("second", "Second");
            second.AddMethod(Method("second.a"));

            var domain = new Domain("d", "D", new[] { second, first });

            Assert.That(domain.Methods.Select(method => method.Id), Is.EqualTo(new[] { "second.a", "first.a", "first.b" }));
        }

        /// <summary>Two compound objects with the same ID are a problem.</summary>
        [Test]
        public void Constructor_TwoCompoundsSameId_ThrowsDomainDefinitionException()
        {
            Assert.Throws<DomainDefinitionException>(
                () => new Domain("d", "D", new[] { new CompoundTask("a", "A"), new CompoundTask("a", "Other A") }));
        }

        /// <summary>Two primitive objects with the same ID are a problem.</summary>
        [Test]
        public void Constructor_TwoPrimitivesSameId_ThrowsDomainDefinitionException()
        {
            var root = new CompoundTask("root", "Root");
            root.AddMethod(Method("root.go", new PrimitiveTask("step", "Step", null), new PrimitiveTask("step", "Step", null)));

            Assert.Throws<DomainDefinitionException>(() => new Domain("d", "D", new[] { root }));
        }

        /// <summary>The same method ID in two compounds is a problem.</summary>
        [Test]
        public void Constructor_SameMethodIdInTwoCompounds_ThrowsDomainDefinitionException()
        {
            var first = new CompoundTask("first", "First");
            first.AddMethod(Method("shared.go"));
            var second = new CompoundTask("second", "Second");
            second.AddMethod(Method("shared.go"));

            Assert.Throws<DomainDefinitionException>(() => new Domain("d", "D", new[] { first, second }));
        }

        /// <summary>One method object attached to two compounds is a problem.</summary>
        [Test]
        public void Constructor_SameMethodObjectInTwoCompounds_ThrowsDomainDefinitionException()
        {
            var method = Method("shared.go");
            var first = new CompoundTask("first", "First");
            first.AddMethod(method);
            var second = new CompoundTask("second", "Second");
            second.AddMethod(method);

            Assert.Throws<DomainDefinitionException>(() => new Domain("d", "D", new[] { first, second }));
        }

        /// <summary>A compound and a primitive may share an ID.</summary>
        [Test]
        public void Constructor_CompoundAndPrimitiveSameId_Builds()
        {
            var getC = new CompoundTask("get_c", "Get C");
            getC.AddMethod(Method("get_c.direct", new PrimitiveTask("get_c", "Get C", "htn.get_c")));

            Assert.DoesNotThrow(() => new Domain("d", "D", new[] { getC }));
        }

        /// <summary>Two problems are listed in one exception.</summary>
        [Test]
        public void Constructor_TwoProblems_ListsBoth()
        {
            var root = new CompoundTask("root", "Root");
            root.AddMethod(Method("root.go", new PrimitiveTask("step", "Step", null), new PrimitiveTask("step", "Step", null)));

            Assert.That(
                () => new Domain("d", "D", new[] { root, new CompoundTask("root", "Other Root") }),
                Throws.TypeOf<DomainDefinitionException>().With.Property("Problems").EqualTo(new[]
                {
                    "Duplicate compound ID 'root'",
                    "Duplicate primitive ID 'step'",
                }));
        }

        /// <summary>The domain ID is one segment.</summary>
        [Test]
        public void Constructor_InvalidDomainId_ThrowsDomainDefinitionException()
        {
            Assert.Throws<DomainDefinitionException>(() => new Domain("combat/ai", "Combat", new CompoundTask[0]));
        }

        /// <summary>A domain may have no compounds.</summary>
        [Test]
        public void Constructor_NoCompounds_Builds()
        {
            Assert.That(new Domain("empty", "Empty", new CompoundTask[0]).Compounds, Is.Empty);
        }

        /// <summary>The library and the constraints used are both kept.</summary>
        [Test]
        public void Constraints_LibraryAndUsedConstraint_ContainsBoth()
        {
            var library = new ConstraintLibrary(new[] { Constraint.Named("Unused", c => c.Is("u", 1)) });
            var root = new CompoundTask("root", "Root");
            root.AddMethod(new Method("root.go", "Go", new[] { HasAmmo }, new ITask[0]));

            var domain = new Domain("d", "D", new[] { root }, library);

            Assert.That(domain.Constraints.Constraints.Select(c => c.Name), Is.EqualTo(new[] { "Unused", "Has Ammo" }));
        }

        /// <summary>Equal constraints with the same name are kept once.</summary>
        [Test]
        public void Constraints_EqualConstraintsSameName_KeptOnce()
        {
            var root = new CompoundTask("root", "Root");
            root.AddMethod(new Method("root.a", "A", new[] { HasAmmo }, new ITask[0]));
            root.AddMethod(new Method("root.b", "B", new[] { Constraint.Named("Has Ammo", c => c.Greater("Ammo", 0)) }, new ITask[0]));

            Assert.That(new Domain("d", "D", new[] { root }).Constraints.Count, Is.EqualTo(1));
        }

        /// <summary>Different constraints with the same name are a problem.</summary>
        [Test]
        public void Constructor_DifferentConstraintsSameName_ThrowsDomainDefinitionException()
        {
            var root = new CompoundTask("root", "Root");
            root.AddMethod(new Method("root.a", "A", new[] { HasAmmo }, new ITask[0]));
            root.AddMethod(new Method("root.b", "B", new[] { Constraint.Named("Has Ammo", c => c.Greater("Ammo", 5)) }, new ITask[0]));

            Assert.Throws<DomainDefinitionException>(() => new Domain("d", "D", new[] { root }));
        }

        /// <summary>Different effect sets with the same name are a problem.</summary>
        [Test]
        public void Constructor_DifferentEffectSetsSameName_ThrowsDomainDefinitionException()
        {
            var first = new PrimitiveTask("first", "First", null, null, new[] { EffectSet.Named("Gain", EffectType.PlanOnly, e => e.Set("a", 1)) });
            var second = new PrimitiveTask("second", "Second", null, null, new[] { EffectSet.Named("Gain", EffectType.PlanOnly, e => e.Set("a", 2)) });
            var root = new CompoundTask("root", "Root");
            root.AddMethod(Method("root.go", first, second));

            Assert.Throws<DomainDefinitionException>(() => new Domain("d", "D", new[] { root }));
        }

        /// <summary>Building a domain freezes its compounds.</summary>
        [Test]
        public void Constructor_Built_FreezesCompounds()
        {
            RecursiveCombat(out var attack);

            Assert.That(attack.IsFrozen, Is.True);
        }

        /// <summary>A known method ID finds its method.</summary>
        [Test]
        public void GetMethod_KnownId_ReturnsMethod()
        {
            Assert.That(RecursiveCombat(out _).GetMethod("attack.reload").Id, Is.EqualTo("attack.reload"));
        }

        /// <summary>An unknown compound ID fails with the IDs in the message.</summary>
        [Test]
        public void GetCompound_UnknownId_ThrowsKeyNotFoundException()
        {
            Assert.That(
                () => RecursiveCombat(out _).GetCompound("defend"),
                Throws.TypeOf<KeyNotFoundException>().With.Message.EqualTo("Domain 'combat' has no compound 'defend'"));
        }

        /// <summary>An unknown primitive ID is not found.</summary>
        [Test]
        public void TryGetPrimitive_UnknownId_ReturnsFalse()
        {
            Assert.That(RecursiveCombat(out _).TryGetPrimitive("jump", out _), Is.False);
        }

        /// <summary>A method's owner is its compound.</summary>
        [Test]
        public void GetOwner_Method_ReturnsItsCompound()
        {
            var domain = RecursiveCombat(out var attack);

            Assert.That(domain.GetOwner(domain.GetMethod("attack.fire")), Is.SameAs(attack));
        }

        /// <summary>A method of another domain has no owner here.</summary>
        [Test]
        public void GetOwner_ForeignMethod_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => RecursiveCombat(out _).GetOwner(Method("elsewhere.go")));
        }

        private static Domain RecursiveCombat(out CompoundTask attack)
        {
            attack = new CompoundTask("attack", "Attack", isBehavior: true);
            var aim = new PrimitiveTask("aim", "Aim", "htn.aim");
            var shoot = new PrimitiveTask("shoot", "Shoot", "htn.shoot");
            var reload = new PrimitiveTask("reload", "Reload", "htn.reload");
            attack.AddMethod(new Method("attack.fire", "Fire", new[] { HasAmmo }, new ITask[] { aim, shoot, attack }));
            attack.AddMethod(new Method("attack.reload", "Reload", new[] { HasNoAmmo }, new ITask[] { reload }));
            return new Domain("combat", "Combat", new[] { attack });
        }

        private static Method Method(string id, params ITask[] subtasks)
        {
            return new Method(id, id, new Constraint[0], subtasks);
        }

        private static IEnumerable<string> Ids(IEnumerable<ITask> tasks)
        {
            return tasks.Select(task => task.Id);
        }
    }
}
