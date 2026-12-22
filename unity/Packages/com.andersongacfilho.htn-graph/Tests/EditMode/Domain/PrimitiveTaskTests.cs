namespace HtnGraph.Tests.Domain
{
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of primitive tasks: construction, preconditions and effect application.</summary>
    public class PrimitiveTaskTests
    {
        /// <summary>An invalid ID is rejected.</summary>
        [Test]
        public void Constructor_InvalidId_ThrowsDomainDefinitionException()
        {
            Assert.Throws<DomainDefinitionException>(() => new PrimitiveTask("Get A", "Get A", "htn.get_a"));
        }

        /// <summary>A blank name is rejected.</summary>
        [Test]
        public void Constructor_BlankName_ThrowsDomainDefinitionException()
        {
            Assert.Throws<DomainDefinitionException>(() => new PrimitiveTask("get_a", " ", "htn.get_a"));
        }

        /// <summary>A primitive may have no action yet.</summary>
        [Test]
        public void Constructor_NullActionId_IsAllowed()
        {
            Assert.That(new PrimitiveTask("get_a", "Get A", null).ActionId, Is.Null);
        }

        /// <summary>A blank action ID is rejected.</summary>
        [Test]
        public void Constructor_BlankActionId_ThrowsDomainDefinitionException()
        {
            Assert.Throws<DomainDefinitionException>(() => new PrimitiveTask("get_a", "Get A", "  "));
        }

        /// <summary>The ID is trimmed.</summary>
        [Test]
        public void Constructor_IdWithSpaces_IsTrimmed()
        {
            Assert.That(new PrimitiveTask("  get_a ", "Get A", null).Id, Is.EqualTo("get_a"));
        }

        /// <summary>A missing key fails the preconditions.</summary>
        [Test]
        public void ArePreconditionsSatisfied_MissingKey_IsFalse()
        {
            var task = new PrimitiveTask("shoot", "Shoot", null, new[] { Constraint.Named("Has Ammo", c => c.Greater("Ammo", 0)) });

            Assert.That(task.ArePreconditionsSatisfied(new WorldState()), Is.False);
        }

        /// <summary>Planning applies a PlanOnly set.</summary>
        [Test]
        public void ApplyPlanningEffects_PlanOnlySet_IsApplied()
        {
            var state = new WorldState();
            Task(EffectType.PlanOnly).ApplyPlanningEffects(state);

            Assert.That(state.ContainsKey("HasC"), Is.True);
        }

        /// <summary>Execution skips a PlanOnly set.</summary>
        [Test]
        public void ApplyExecutionEffects_PlanOnlySet_IsSkipped()
        {
            var state = new WorldState();
            Task(EffectType.PlanOnly).ApplyExecutionEffects(state);

            Assert.That(state.ContainsKey("HasC"), Is.False);
        }

        /// <summary>Execution applies a PlanAndExecute set.</summary>
        [Test]
        public void ApplyExecutionEffects_PlanAndExecuteSet_IsApplied()
        {
            var state = new WorldState();
            Task(EffectType.PlanAndExecute).ApplyExecutionEffects(state);

            Assert.That(state.ContainsKey("HasC"), Is.True);
        }

        private static PrimitiveTask Task(EffectType type)
        {
            var effects = new[] { EffectSet.Named("Has C", type, e => e.Set("HasC", true)) };
            return new PrimitiveTask("get_c", "Get C", "htn.get_c", null, effects);
        }
    }
}
