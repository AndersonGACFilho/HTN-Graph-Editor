namespace HtnGraph.Tests.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine.TestTools.Constraints;
    using Is = UnityEngine.TestTools.Constraints.Is;

    /// <summary>Tests of compound tasks: methods in port order, freezing and feasible methods.</summary>
    public class CompoundTaskTests
    {
        /// <summary>Methods keep the order they were added in.</summary>
        [Test]
        public void AddMethod_TwoMethods_KeepsPortOrder()
        {
            var attack = new CompoundTask("attack", "Attack");
            attack.AddMethod(EmptyMethod("attack.fire"));
            attack.AddMethod(EmptyMethod("attack.reload"));

            Assert.That(attack.Methods.Select(method => method.Id), Is.EqualTo(new[] { "attack.fire", "attack.reload" }));
        }

        /// <summary>Two methods with the same ID in one compound are rejected.</summary>
        [Test]
        public void AddMethod_DuplicateIdInSameCompound_ThrowsDomainDefinitionException()
        {
            var attack = new CompoundTask("attack", "Attack");
            attack.AddMethod(EmptyMethod("attack.fire"));

            Assert.Throws<DomainDefinitionException>(() => attack.AddMethod(EmptyMethod("attack.fire")));
        }

        /// <summary>A compound used by a built domain cannot change.</summary>
        [Test]
        public void AddMethod_AfterDomainBuilt_ThrowsInvalidOperationException()
        {
            var attack = new CompoundTask("attack", "Attack");
            new HtnGraph.Domain.Domain("combat", "Combat", new[] { attack });

            Assert.Throws<InvalidOperationException>(() => attack.AddMethod(EmptyMethod("attack.fire")));
        }

        /// <summary>A method may call its own compound (recursion).</summary>
        [Test]
        public void AddMethod_SelfReference_IsAllowed()
        {
            var attack = new CompoundTask("attack", "Attack");

            Assert.DoesNotThrow(() => attack.AddMethod(
                new Method("attack.again", "Again", new Constraint[0], new ITask[] { attack })));
        }

        /// <summary>Only feasible methods are collected, in port order.</summary>
        [Test]
        public void CollectFeasibleMethods_TwoFeasibleOfThree_ReturnsThemInPortOrder()
        {
            var compound = ThreeMethods();
            var feasible = new List<Method>();
            compound.CollectFeasibleMethods(State(("a", true), ("c", true)), feasible);

            Assert.That(feasible.Select(method => method.Id), Is.EqualTo(new[] { "pick.a", "pick.c" }));
        }

        /// <summary>The destination is cleared first.</summary>
        [Test]
        public void CollectFeasibleMethods_NonEmptyDestination_ClearsItFirst()
        {
            var compound = ThreeMethods();
            var feasible = new List<Method> { EmptyMethod("old.method") };
            compound.CollectFeasibleMethods(new WorldState(), feasible);

            Assert.That(feasible, Is.Empty);
        }

        /// <summary>A condition error propagates.</summary>
        [Test]
        public void CollectFeasibleMethods_TypeErrorInCondition_ThrowsWorldValueException()
        {
            var compound = new CompoundTask("pick", "Pick");
            compound.AddMethod(new Method("pick.a", "A", new[] { Constraint.Named("Enough", c => c.Greater("a", 0)) }, new ITask[0]));

            Assert.Throws<WorldValueException>(() => compound.CollectFeasibleMethods(State(("a", true)), new List<Method>()));
        }

        /// <summary>Collecting feasible methods allocates nothing after warm-up.</summary>
        [Test]
        public void CollectFeasibleMethods_FeasibleMethods_DoesNotAllocate()
        {
            var compound = ThreeMethods();
            var state = State(("a", true), ("b", true), ("c", true));
            var feasible = new List<Method>();
            compound.CollectFeasibleMethods(state, feasible);

            Assert.That(() => compound.CollectFeasibleMethods(state, feasible), Is.Not.AllocatingGCMemory());
        }

        /// <summary>The Behavior tag is off by default.</summary>
        [Test]
        public void IsBehavior_DefaultConstructor_IsFalse()
        {
            Assert.That(new CompoundTask("attack", "Attack").IsBehavior, Is.False);
        }

        private static Method EmptyMethod(string id)
        {
            return new Method(id, "Method", new Constraint[0], new ITask[0]);
        }

        private static CompoundTask ThreeMethods()
        {
            var compound = new CompoundTask("pick", "Pick");
            foreach (var key in new[] { "a", "b", "c" })
            {
                var condition = Constraint.Named("Has " + key, c => c.Is(key, true));
                compound.AddMethod(new Method("pick." + key, key, new[] { condition }, new ITask[0]));
            }

            return compound;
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
    }
}
