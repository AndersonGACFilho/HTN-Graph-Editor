namespace HtnGraph.Tests.Domain
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of methods: construction, subtasks, feasibility and invariants.</summary>
    public class MethodTests
    {
        /// <summary>The spec's ID format is accepted.</summary>
        [Test]
        public void Constructor_SpecIdFormat_IsAccepted()
        {
            Assert.That(Method("ensure_has_key.acquire_key").Id, Is.EqualTo("ensure_has_key.acquire_key"));
        }

        /// <summary>An invalid ID is rejected.</summary>
        [Test]
        public void Constructor_InvalidId_ThrowsDomainDefinitionException()
        {
            Assert.Throws<DomainDefinitionException>(() => Method("Attack.Fire"));
        }

        /// <summary>A blank name is rejected.</summary>
        [Test]
        public void Constructor_BlankName_ThrowsDomainDefinitionException()
        {
            Assert.Throws<DomainDefinitionException>(
                () => new Method("attack.fire", "", new Constraint[0], new ITask[0]));
        }

        /// <summary>A subtask of another ITask implementation is rejected.</summary>
        [Test]
        public void Constructor_UnknownTaskImplementation_ThrowsUnknownTaskTypeException()
        {
            Assert.Throws<UnknownTaskTypeException>(
                () => new Method("attack.fire", "Fire", new Constraint[0], new ITask[] { new ForeignTask() }));
        }

        /// <summary>A null subtask is rejected.</summary>
        [Test]
        public void Constructor_NullSubtask_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(
                () => new Method("attack.fire", "Fire", new Constraint[0], new ITask[] { null }));
        }

        /// <summary>A method may have no subtasks.</summary>
        [Test]
        public void Constructor_NoSubtasks_IsAllowed()
        {
            Assert.That(Method("ensure_has_key.already_has_key").Subtasks, Is.Empty);
        }

        /// <summary>Without invariants, the list is empty.</summary>
        [Test]
        public void Constructor_NoInvariants_HasEmptyInvariants()
        {
            Assert.That(Method("attack.fire").Invariants, Is.Empty);
        }

        /// <summary>A failing precondition makes the method infeasible.</summary>
        [Test]
        public void IsFeasible_PreconditionFails_IsFalse()
        {
            var method = Method("route.safe", pre: Constraint.Named("Ready", c => c.Is("ready", true)));

            Assert.That(method.IsFeasible(State(("ready", false))), Is.False);
        }

        /// <summary>A failing invariant makes the method infeasible.</summary>
        [Test]
        public void IsFeasible_InvariantFails_IsFalse()
        {
            var method = Method("route.safe", inv: Constraint.Named("Dangerous", c => c.Is("danger", true)));

            Assert.That(method.IsFeasible(State(("danger", false))), Is.False);
        }

        /// <summary>A precondition and an invariant on the same key are both evaluated.</summary>
        [Test]
        public void IsFeasible_SameKeyInPreconditionAndInvariant_EvaluatesBoth()
        {
            var method = Method(
                "route.safe",
                pre: Constraint.Named("X is one", c => c.Is("x", 1)),
                inv: Constraint.Named("X is two", c => c.Is("x", 2)));

            Assert.That(method.IsFeasible(State(("x", 1))), Is.False);
        }

        /// <summary>The invariant test ignores preconditions.</summary>
        [Test]
        public void AreInvariantsSatisfied_FailingPrecondition_IsTrue()
        {
            var method = Method("route.safe", pre: Constraint.Named("Ready", c => c.Is("ready", true)));

            Assert.That(method.AreInvariantsSatisfied(State(("ready", false))), Is.True);
        }

        private static Method Method(string id, Constraint pre = null, Constraint inv = null)
        {
            return new Method(
                id,
                "Method",
                pre == null ? new Constraint[0] : new[] { pre },
                new ITask[0],
                inv == null ? null : new[] { inv });
        }

        private static WorldState State(params (string Key, WorldValue Value)[] entries)
        {
            var state = new WorldState();
            foreach (var (key, value) in entries)
            {
                state.Set(key, value);
            }

            return state;
        }

        private sealed class ForeignTask : ITask
        {
            public string Id => "foreign";

            public string Name => "Foreign";
        }
    }
}
