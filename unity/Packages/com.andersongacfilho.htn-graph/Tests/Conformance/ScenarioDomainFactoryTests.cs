namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the conversion from fixture domains to plugin domains.</summary>
    public class ScenarioDomainFactoryTests
    {
        /// <summary>The key-door domain reaches its five primitives.</summary>
        [Test]
        public void Build_KeyDoor_CreatesFiveRootReachablePrimitives()
        {
            Assert.That(Build("01-key-door-single-plan").Domain.Primitives, Has.Count.EqualTo(5));
        }

        /// <summary>A subtask naming a compound uses that compound's single object.</summary>
        [Test]
        public void Build_SubtaskNamesCompound_SharesCompoundObject()
        {
            var domain = Build("01-key-door-single-plan").Domain;

            Assert.That(domain.GetMethod("escape.prepare_and_exit").Subtasks[0], Is.SameAs(domain.GetCompound("ensure_has_key")));
        }

        /// <summary>An integer literal becomes an Int world value.</summary>
        [Test]
        public void Build_IntLiteral_CreatesIntWorldValue()
        {
            var domain = Build("08-single-feasible-not-decision").Domain;

            Assert.That(domain.GetMethod("open_gate.force").Preconditions[0].Conditions[0].Expected.Kind, Is.EqualTo(WorldValueKind.Int));
        }

        /// <summary>A "not" effect has no operand.</summary>
        [Test]
        public void Build_NotEffect_HasNoOperand()
        {
            var primitive = new ScenarioPrimitive("toggle", new ScenarioCondition[0], new[] { new ScenarioEffect("lit", "not", null) });
            var compound = new ScenarioCompound("flip", new[] { new ScenarioMethod("flip.once", new ScenarioCondition[0], new ScenarioCondition[0], new[] { "toggle" }) });
            var scenario = new Scenario(
                "not-effect", "Not effect", new[] { "planning" }, "handWritten", null,
                new ScenarioDomain(new[] { primitive }, new[] { compound }, new[] { "flip" }),
                null, null, new KeyValuePair<string, ScenarioValue>[0], new ScenarioChange[0],
                new Dictionary<string, IReadOnlyList<string>>(), new ScenarioCondition[0], new ScenarioCondition[0],
                100, 5, new Dictionary<string, double>(), null);
            var effect = ScenarioDomainFactory.Build(scenario).Domain.GetPrimitive("toggle").Effects[0].Effects[0];

            Assert.That((effect.Operator, effect.Value), Is.EqualTo((EffectOperator.Not, default(WorldValue))));
        }

        /// <summary>A primitive without preconditions has no constraint.</summary>
        [Test]
        public void Build_EmptyPreconditions_OmitsConstraint()
        {
            Assert.That(Build("03-safe-route-invariant").Domain.GetPrimitive("take_detour").Preconditions, Is.Empty);
        }

        private static (Domain Domain, IReadOnlyList<ITask> Roots) Build(string scenarioId)
        {
            return ScenarioDomainFactory.Build(ScenarioLoader.LoadAll().Single(scenario => scenario.Id == scenarioId));
        }
    }
}
