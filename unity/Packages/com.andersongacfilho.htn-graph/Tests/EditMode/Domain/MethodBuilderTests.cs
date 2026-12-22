namespace HtnGraph.Tests.Domain
{
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using NUnit.Framework;

    /// <summary>Tests of the method builder: ports, calls, reuse and constraint references.</summary>
    public class MethodBuilderTests
    {
        /// <summary>Subtasks keep the order of their calls.</summary>
        [Test]
        public void Build_SubtaskCalls_KeepPortOrder()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Action("Aim").End().Action("Shoot").End().Call("Attack");

            Assert.That(SubtaskIds(builder.Build(), "attack.fire"), Is.EqualTo(new[] { "aim", "shoot", "attack" }));
        }

        /// <summary>Conditions between subtasks do not change the ports.</summary>
        [Test]
        public void Build_ConditionsInterleavedWithSubtasks_DoNotChangePorts()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire")
                .Action("Aim").End()
                .Condition("Ready", c => c.Is("ready", true))
                .Action("Shoot");

            Assert.That(SubtaskIds(builder.Build(), "attack.fire"), Is.EqualTo(new[] { "aim", "shoot" }));
        }

        /// <summary>Calling the method's own compound builds recursion.</summary>
        [Test]
        public void Call_OwnCompound_BuildsRecursion()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Again").Call("Attack");
            var domain = builder.Build();

            Assert.That(domain.GetMethod("attack.again").Subtasks.Single(), Is.SameAs(domain.GetCompound("attack")));
        }

        /// <summary>A call to a compound declared later resolves.</summary>
        [Test]
        public void Call_CompoundDeclaredLater_Resolves()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Live").Method("Defend").Call("Defend");
            builder.Compound("Defend");

            Assert.That(SubtaskIds(builder.Build(), "live.defend"), Is.EqualTo(new[] { "defend" }));
        }

        /// <summary>A call by ID resolves.</summary>
        [Test]
        public void Call_ById_Resolves()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Live").Method("Defend").Call("guard");
            builder.Compound("Defend", "guard");

            Assert.That(SubtaskIds(builder.Build(), "live.defend"), Is.EqualTo(new[] { "guard" }));
        }

        /// <summary>A call to an unknown compound is reported.</summary>
        [Test]
        public void Call_UnknownCompound_ReportsProblem()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Live").Method("Defend").Call("Defend");

            DomainBuilderTests.AssertProblem(builder, "Method 'live.defend' calls unknown compound 'Defend'");
        }

        /// <summary>A name shared by two compounds is ambiguous.</summary>
        [Test]
        public void Call_AmbiguousName_ReportsProblem()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Live").Method("Go").Call("Move");
            builder.Compound("Move", "move_fast");
            builder.Compound("Move", "move_slow");

            DomainBuilderTests.AssertProblem(builder, "Call 'Move' in method 'live.go' is ambiguous: move_fast, move_slow");
        }

        /// <summary>UsePrimitive reuses the declared instance.</summary>
        [Test]
        public void UsePrimitive_DeclaredInOtherMethod_ReusesSameInstance()
        {
            var builder = new DomainBuilder("D");
            var attack = builder.Compound("Attack");
            attack.Method("Fire").Action("Aim");
            attack.Method("Reload").UsePrimitive("Aim");
            var domain = builder.Build();

            Assert.That(domain.GetMethod("attack.reload").Subtasks.Single(), Is.SameAs(domain.GetMethod("attack.fire").Subtasks.Single()));
        }

        /// <summary>An unknown primitive is reported.</summary>
        [Test]
        public void UsePrimitive_UnknownName_ReportsProblem()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Reload").UsePrimitive("Aim");

            DomainBuilderTests.AssertProblem(builder, "Method 'attack.reload' uses unknown primitive 'Aim'");
        }

        /// <summary>A prebuilt primitive is added as the same instance.</summary>
        [Test]
        public void Task_PrebuiltPrimitive_AddsSameInstance()
        {
            var aim = new PrimitiveTask("aim", "Aim", "demo.aim");
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Task(aim);

            Assert.That(builder.Build().GetMethod("attack.fire").Subtasks.Single(), Is.SameAs(aim));
        }

        /// <summary>An unsupported task type fails at once.</summary>
        [Test]
        public void Task_UnknownTaskType_ThrowsUnknownTaskTypeException()
        {
            var method = new DomainBuilder("D").Compound("Attack").Method("Fire");

            Assert.Throws<UnknownTaskTypeException>(() => method.Task(new ForeignTask()));
        }

        /// <summary>A constraint object becomes a precondition.</summary>
        [Test]
        public void Condition_ConstraintObject_AddsPrecondition()
        {
            var ready = Constraint.Named("Ready", c => c.Is("ready", true));
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Condition(ready);

            Assert.That(builder.Build().GetMethod("attack.fire").Preconditions.Single(), Is.SameAs(ready));
        }

        /// <summary>A constraint registered with AddConstraint resolves by name.</summary>
        [Test]
        public void Condition_RegisteredName_ResolvesFromLibrary()
        {
            var hasAandB = Constraint.Named("Has A and B", c => c.Is("HasA", true).Is("HasB", true));
            var builder = new DomainBuilder("D").AddConstraint(hasAandB);
            builder.Compound("Get C").Method("Direct").Condition("Has A and B");

            Assert.That(builder.Build().GetMethod("get_c.direct").Preconditions.Single(), Is.SameAs(hasAandB));
        }

        /// <summary>An inline definition made later in the chain resolves by name.</summary>
        [Test]
        public void Condition_InlineDefinitionDeclaredLater_ResolvesByName()
        {
            var builder = new DomainBuilder("D");
            var compound = builder.Compound("Get C");
            compound.Method("Direct").Condition("Has A and B");
            compound.Method("Other").Condition("Has A and B", c => c.Is("HasA", true).Is("HasB", true));

            Assert.That(builder.Build().GetMethod("get_c.direct").Preconditions.Single().Name, Is.EqualTo("Has A and B"));
        }

        /// <summary>An unknown constraint name is reported.</summary>
        [Test]
        public void Condition_UnknownName_ReportsProblem()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Get C").Method("Direct").Condition("Has A and B");

            DomainBuilderTests.AssertProblem(builder, "Method 'get_c.direct' references unknown constraint 'Has A and B'");
        }

        /// <summary>An inline definition is registered in the domain's constraints.</summary>
        [Test]
        public void Condition_InlineDefinition_RegistersInDomainConstraints()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Attack").Method("Fire").Condition("Can Shoot", c => c.Greater("Ammo", 0));

            Assert.That(builder.Build().Constraints.Contains("Can Shoot"), Is.True);
        }

        /// <summary>Two different inline definitions with one name are reported.</summary>
        [Test]
        public void Condition_TwoDifferentInlineDefinitionsSameName_ReportsProblem()
        {
            var builder = new DomainBuilder("D");
            var compound = builder.Compound("Attack");
            compound.Method("Fire").Condition("Ready", c => c.Is("ready", true));
            compound.Method("Wait").Condition("Ready", c => c.Is("ready", false));

            DomainBuilderTests.AssertProblem(builder, "Two different constraints named 'Ready'");
        }

        /// <summary>Two equal inline definitions with one name are kept once.</summary>
        [Test]
        public void Condition_TwoEqualInlineDefinitionsSameName_KeepsOne()
        {
            var builder = new DomainBuilder("D");
            var compound = builder.Compound("Attack");
            compound.Method("Fire").Condition("Ready", c => c.Is("ready", true));
            compound.Method("Wait").Condition("Ready", c => c.Is("ready", true));

            Assert.That(builder.Build().Constraints.Count, Is.EqualTo(1));
        }

        /// <summary>An inline invariant is added as an invariant.</summary>
        [Test]
        public void Invariant_InlineDefinition_AddsInvariant()
        {
            var builder = new DomainBuilder("D");
            builder.Compound("Route").Method("Safe").Invariant("Dangerous", c => c.Is("route_is_dangerous", true));

            Assert.That(builder.Build().GetMethod("route.safe").Invariants.Single().Name, Is.EqualTo("Dangerous"));
        }

        /// <summary>A registered constraint resolves as an invariant.</summary>
        [Test]
        public void Invariant_RegisteredName_ResolvesFromLibrary()
        {
            var dangerous = Constraint.Named("Dangerous", c => c.Is("route_is_dangerous", true));
            var builder = new DomainBuilder("D").AddConstraint(dangerous);
            builder.Compound("Route").Method("Safe").Invariant("Dangerous");

            Assert.That(builder.Build().GetMethod("route.safe").Invariants.Single(), Is.SameAs(dangerous));
        }

        private static string[] SubtaskIds(HtnGraph.Domain.Domain domain, string methodId)
        {
            return domain.GetMethod(methodId).Subtasks.Select(task => task.Id).ToArray();
        }

        private sealed class ForeignTask : ITask
        {
            public string Id => "foreign";

            public string Name => "Foreign";
        }
    }
}
