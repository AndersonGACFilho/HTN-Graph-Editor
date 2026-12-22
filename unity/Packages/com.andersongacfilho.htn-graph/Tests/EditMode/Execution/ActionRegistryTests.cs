namespace HtnGraph.Tests.Execution
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using NUnit.Framework;

    /// <summary>Tests of action registration by ID, discovery, inline lambdas and creation.</summary>
    public class ActionRegistryTests
    {
        /// <summary>A registered ID is reported.</summary>
        [Test]
        public void Register_ValidId_ContainsReturnsTrue()
        {
            var registry = new ActionRegistry();
            registry.Register("test.aim", () => new RecordingAction());

            Assert.That(registry.Contains("test.aim"), Is.True);
        }

        /// <summary>An ID without a namespace fails.</summary>
        [Test]
        public void Register_MalformedId_ThrowsArgumentException()
        {
            Assert.That(
                () => new ActionRegistry().Register("Aim", () => new RecordingAction()),
                Throws.ArgumentException.With.Message.StartsWith("Action id 'Aim' must match " + ActionRegistry.IdPattern + "."));
        }

        /// <summary>Registering an ID twice fails.</summary>
        [Test]
        public void Register_DuplicateId_ThrowsInvalidOperationException()
        {
            var registry = new ActionRegistry();
            registry.Register("test.aim", () => new RecordingAction());

            Assert.That(
                () => registry.Register("test.aim", () => new RecordingAction()),
                Throws.InvalidOperationException.With.Message.EqualTo("Action id 'test.aim' is already registered."));
        }

        /// <summary>Registering the same type twice is a no-op.</summary>
        [Test]
        public void RegisterType_SameTypeTwice_IsNoOp()
        {
            var registry = new ActionRegistry();
            registry.Register<AttributedAction>();
            registry.Register<AttributedAction>();

            Assert.That(registry.ActionIds, Is.EqualTo(new[] { "test.attributed" }));
        }

        /// <summary>A type without the attribute fails.</summary>
        [Test]
        public void RegisterType_MissingAttribute_ThrowsArgumentException()
        {
            Assert.That(
                () => new ActionRegistry().Register(typeof(UnattributedAction)),
                Throws.ArgumentException.With.Message.StartsWith("Type " + typeof(UnattributedAction).FullName
                    + " must derive from HtnAction, carry [HtnAction] and have a public parameterless constructor."));
        }

        /// <summary>Discovery registers only attributed action classes.</summary>
        [Test]
        public void RegisterAll_MixedTypes_RegistersOnlyAttributedActions()
        {
            var registry = new ActionRegistry();
            registry.RegisterAll(new[] { typeof(AttributedAction), typeof(UnattributedAction), typeof(string) });

            Assert.That(registry.ActionIds, Is.EqualTo(new[] { "test.attributed" }));
        }

        /// <summary>Discovery skips abstract classes.</summary>
        [Test]
        public void RegisterAll_AbstractType_IsSkipped()
        {
            var registry = new ActionRegistry();
            registry.RegisterAll(new[] { typeof(AbstractAction) });

            Assert.That(registry.ActionIds, Is.Empty);
        }

        /// <summary>A delegate registration creates DelegateAction instances.</summary>
        [Test]
        public void RegisterDelegate_Create_ReturnsDelegateAction()
        {
            var registry = new ActionRegistry();
            registry.RegisterDelegate("test.wait", context => TaskStatus.Success);

            Assert.That(registry.Create("test.wait"), Is.InstanceOf<DelegateAction>());
        }

        /// <summary>Inline lambdas collected by a builder are registered under their generated IDs.</summary>
        [Test]
        public void RegisterInline_BuilderLambda_RegistersGeneratedId()
        {
            var builder = BuilderWithLambda("aim", null);
            builder.Build();
            var registry = new ActionRegistry();
            registry.RegisterInline(builder.InlineActions);

            Assert.That(registry.Contains("inline.aim"), Is.True);
        }

        /// <summary>Registering the same definitions again (shared registry) is a no-op.</summary>
        [Test]
        public void RegisterInline_SameDefinitionTwice_IsNoOp()
        {
            var builder = BuilderWithLambda("aim", null);
            builder.Build();
            var registry = new ActionRegistry();
            registry.RegisterInline(builder.InlineActions);
            registry.RegisterInline(builder.InlineActions);

            Assert.That(registry.ActionIds, Is.EqualTo(new[] { "inline.aim" }));
        }

        /// <summary>The built primitive carries the generated action ID.</summary>
        [Test]
        public void PrimitiveBuilderDo_Lambda_BindsGeneratedActionId()
        {
            var domain = BuilderWithLambda("aim", null).Build();

            Assert.That(domain.GetPrimitive("aim").ActionId, Is.EqualTo("inline.aim"));
        }

        /// <summary>The definition records the line where Do was called.</summary>
        [Test]
        public void PrimitiveBuilderDo_Lambda_CapturesSourceLine()
        {
            var builder = new DomainBuilder("combat");
            var primitive = builder.Compound("root").Method("only").Action("aim");
            var line = CurrentLine() + 1;
            primitive.Do(context => TaskStatus.Success);
            builder.Build();

            Assert.That(builder.InlineActions[0].SourceLine, Is.EqualTo(line));
        }

        /// <summary>Slashes in a qualified primitive ID become dots.</summary>
        [Test]
        public void PrimitiveBuilderDo_QualifiedPrimitive_ReplacesSlashWithDot()
        {
            var domain = BuilderWithLambda("Aim", "combat/aim").Build();

            Assert.That(domain.GetPrimitive("combat/aim").ActionId, Is.EqualTo("inline.combat.aim"));
        }

        /// <summary>Create never caches.</summary>
        [Test]
        public void Create_TwoCalls_ReturnsDistinctInstances()
        {
            var registry = new ActionRegistry();
            registry.Register<AttributedAction>();

            Assert.That(registry.Create("test.attributed"), Is.Not.SameAs(registry.Create("test.attributed")));
        }

        /// <summary>Creating an unknown ID fails.</summary>
        [Test]
        public void Create_UnknownId_ThrowsKeyNotFoundException()
        {
            Assert.That(
                () => new ActionRegistry().Create("test.missing"),
                Throws.TypeOf<KeyNotFoundException>().With.Message.EqualTo("No action is registered with id 'test.missing'."));
        }

        private static DomainBuilder BuilderWithLambda(string name, string id)
        {
            var builder = new DomainBuilder("combat");
            builder.Compound("root").Method("only").Action(name, id).Do(context => TaskStatus.Success);
            return builder;
        }

        private static int CurrentLine([System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            return line;
        }

        /// <summary>Attributed action class.</summary>
        [HtnAction("test.attributed")]
        public sealed class AttributedAction : HtnAction
        {
            /// <inheritdoc/>
            public override TaskStatus Tick(AgentContext context)
            {
                return TaskStatus.Success;
            }
        }

        /// <summary>Action class without the attribute.</summary>
        public sealed class UnattributedAction : HtnAction
        {
            /// <inheritdoc/>
            public override TaskStatus Tick(AgentContext context)
            {
                return TaskStatus.Success;
            }
        }

        /// <summary>Abstract attributed action class.</summary>
        [HtnAction("test.abstract")]
        public abstract class AbstractAction : HtnAction
        {
        }
    }
}
