namespace HtnGraph.Tests.Native
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of planning through the native core's C ABI (ADR 0002, #146).</summary>
    public class NativePlannerTests
    {
        /// <summary>Fixture 01 plans to the fixture's tasks.</summary>
        [Test]
        public void Plan_Fixture01_ReturnsTheFixtureTasks()
        {
            using var fixture = new KeyDoorNativeFixture();
            fixture.Plan();

            Assert.That(fixture.TaskIds(), Is.EqualTo(KeyDoorNativeFixture.ExpectedTasks));
        }

        /// <summary>Fixture 01 emits the fixture's decomposition records, inner methods first.</summary>
        [Test]
        public void Plan_Fixture01_ReturnsTheFixtureRecords()
        {
            using var fixture = new KeyDoorNativeFixture();
            fixture.Plan();

            Assert.That(fixture.RecordTexts(), Is.EqualTo(KeyDoorNativeFixture.ExpectedRecords));
        }

        /// <summary>Fixture 01 plans its only root.</summary>
        [Test]
        public void Plan_Fixture01_ReturnsTrue()
        {
            using var fixture = new KeyDoorNativeFixture();

            Assert.That(fixture.Plan(), Is.True);
        }

        /// <summary>The planner never writes the given state.</summary>
        [Test]
        public void Plan_Fixture01_LeavesTheGivenStateUnchanged()
        {
            using var fixture = new KeyDoorNativeFixture();
            fixture.Plan();
            fixture.State.TryGet(fixture.Key("done"), out var done);

            Assert.That(done, Is.EqualTo(WorldValue.FromBool(false)));
        }

        /// <summary>A free-logic precondition equivalent to the data one gives the fixture's plan.</summary>
        [Test]
        public void Plan_FreeLogicPrecondition_ReturnsTheFixtureTasks()
        {
            KeyDoorNativeFixture fixture = null;
            using (fixture = new KeyDoorNativeFixture(view => view.IsBool(fixture.Key("has_key"), false)))
            {
                fixture.Plan();

                Assert.That(fixture.TaskIds(), Is.EqualTo(KeyDoorNativeFixture.ExpectedTasks));
            }
        }

        /// <summary>The free-logic precondition runs once, when its compound is expanded.</summary>
        [Test]
        public void Plan_FreeLogicPrecondition_RunsTheCallbackOnce()
        {
            var calls = 0;
            using var fixture = new KeyDoorNativeFixture(_ =>
            {
                calls++;
                return true;
            });
            fixture.Plan();

            Assert.That(calls, Is.EqualTo(1));
        }

        /// <summary>A free-logic precondition returning false makes its method infeasible.</summary>
        [Test]
        public void Plan_FreeLogicReturningFalse_ReturnsFalse()
        {
            using var fixture = new KeyDoorNativeFixture(_ => false);

            Assert.That(fixture.Plan(), Is.False);
        }

        /// <summary>An exception thrown by free logic is caught in the callback and rethrown unchanged by Plan.</summary>
        [Test]
        public void Plan_ThrowingFreeLogic_RethrowsTheSameException()
        {
            var thrown = new InvalidOperationException("sensor offline");
            using var fixture = new KeyDoorNativeFixture(_ => throw thrown);

            Assert.That(() => fixture.Plan(), Throws.Exception.SameAs(thrown));
        }

        /// <summary>After a throwing callback the planner still plans.</summary>
        [Test]
        public void Plan_AfterThrowingFreeLogic_PlansAgain()
        {
            var fail = true;
            using var fixture = new KeyDoorNativeFixture(_ => fail ? throw new InvalidOperationException("once") : true);
            MessageOf(() => fixture.Plan());
            fail = false;

            Assert.That(fixture.Plan(), Is.True);
        }

        /// <summary>Planning from inside free logic fails with the C# core's message.</summary>
        [Test]
        public void Plan_FromInsideFreeLogic_ThrowsNotReentrant()
        {
            KeyDoorNativeFixture fixture = null;
            using (fixture = new KeyDoorNativeFixture(_ => fixture.Plan()))
            {
                Assert.That(() => fixture.Plan(), Throws.InvalidOperationException.With.Message.EqualTo("Planner.Plan is not reentrant."));
            }
        }

        /// <summary>Arithmetic on a missing key throws the C# core's exception type.</summary>
        [Test]
        public void Plan_AddOnMissingKey_ThrowsMissingWorldKeyException()
        {
            using var domain = EarnGold(EffectOperator.Add, WorldValue.FromInt(1));

            Assert.That(() => PlanOnce(domain, NativeTasks.Primitive(domain, "earn"), null), Throws.TypeOf<MissingWorldKeyException>());
        }

        /// <summary>The missing-key error carries the C# core's message.</summary>
        [Test]
        public void Plan_AddOnMissingKey_UsesTheMessageOf()
        {
            using var domain = EarnGold(EffectOperator.Add, WorldValue.FromInt(1));
            var expected = new MissingWorldKeyException("gold", EffectOperator.Add).Message;

            Assert.That(() => PlanOnce(domain, NativeTasks.Primitive(domain, "earn"), null), Throws.Exception.With.Message.EqualTo(expected));
        }

        /// <summary>An Int overflow carries the C# core's exception and message.</summary>
        [Test]
        public void Plan_IntOverflow_UsesTheMessageOf()
        {
            using var domain = EarnGold(EffectOperator.Add, WorldValue.FromInt(1));
            var expected = MessageOf(() => WorldValue.Apply(WorldValue.FromInt(long.MaxValue), EffectOperator.Add, WorldValue.FromInt(1)));

            Assert.That(() => PlanOnce(domain, NativeTasks.Primitive(domain, "earn"), WorldValue.FromInt(long.MaxValue)), Throws.TypeOf<OverflowException>().With.Message.EqualTo(expected));
        }

        /// <summary>Arithmetic on a Bool carries the C# core's exception and the message of its effect.</summary>
        [Test]
        public void Plan_AddOnBool_UsesTheMessageOf()
        {
            using var domain = EarnGold(EffectOperator.Subtract, WorldValue.FromInt(1));
            var expected = MessageOf(() => new Effect("gold", EffectOperator.Subtract, 1).Apply(State("gold", WorldValue.FromBool(true))));

            Assert.That(() => PlanOnce(domain, NativeTasks.Primitive(domain, "earn"), WorldValue.FromBool(true)), Throws.TypeOf<WorldValueException>().With.Message.EqualTo(expected));
        }

        /// <summary>An ordering condition on a Bool carries the C# core's exception and the message of its condition.</summary>
        [Test]
        public void Plan_GreaterOnBool_UsesTheMessageOf()
        {
            using var builder = new NativeDomainBuilder("D");
            builder.InternKey("gold");
            builder.Compound("Work").Method("Spend").Action("spend").Condition("Has gold", c => c.Greater("gold", 0));
            using var domain = builder.Build();
            var spend = NativeTasks.Primitive(domain, "spend");
            var expected = MessageOf(() => new Condition("gold", ConditionOperator.Greater, 0).IsSatisfied(State("gold", WorldValue.FromBool(true))));

            Assert.That(() => PlanOnce(domain, spend, WorldValue.FromBool(true)), Throws.TypeOf<WorldValueException>().With.Message.EqualTo(expected));
        }

        /// <summary>Zero raised to a negative power in an effect carries the C# core's exception and message.</summary>
        [Test]
        public void Plan_DivideByZeroEffect_UsesTheMessageOf()
        {
            using var domain = EarnGold(EffectOperator.Power, WorldValue.FromInt(-1));
            var expected = MessageOf(() => new Effect("gold", EffectOperator.Power, -1).Apply(State("gold", WorldValue.FromInt(0))));

            Assert.That(() => PlanOnce(domain, NativeTasks.Primitive(domain, "earn"), WorldValue.FromInt(0)), Throws.TypeOf<DivideByZeroException>().With.Message.EqualTo(expected));
        }

        /// <summary>A String written at run time equals the domain's literal of the same text.</summary>
        [Test]
        public void Plan_StringConditionOnRuntimeText_PlansTheTask()
        {
            using var builder = new NativeDomainBuilder("D");
            var role = builder.InternKey("role");
            builder.Compound("Watch").Method("Patrol").Action("patrol").Condition("Is guard", c => c.Is("role", "guard"));
            using var domain = builder.Build();
            using var state = new NativeWorldState(domain);
            state.Set(role, WorldValue.FromString("gu" + "ard"));
            using var planner = new NativePlanner(domain);

            Assert.That(planner.Plan(state, new[] { NativeTasks.Primitive(domain, "patrol") }), Is.True);
        }

        /// <summary>A failing second root keeps the first root's plan.</summary>
        [Test]
        public void Plan_FailingSecondRoot_CountsOnePlannedRoot()
        {
            using var builder = new NativeDomainBuilder("D");
            var work = builder.Compound("Work").Method("Go");
            work.Action("set").Effect("Raise flag", EffectType.PlanOnly, e => e.Set("flag", true));
            work.Action("needs_unset").Condition("Flag down", c => c.Is("flag", false));
            using var domain = builder.Build();
            using var state = new NativeWorldState(domain);
            using var planner = new NativePlanner(domain);
            planner.Plan(state, new[] { NativeTasks.Primitive(domain, "set"), NativeTasks.Primitive(domain, "needs_unset") });

            Assert.That(planner.PlannedRoots, Is.EqualTo(1));
        }

        // A domain whose primitive "earn" applies `gold op operand`.
        private static NativeDomain EarnGold(EffectOperator op, WorldValue operand)
        {
            using var builder = new NativeDomainBuilder("D");
            builder.InternKey("gold");
            builder.Compound("Work").Method("Earn").Action("earn").Effect("Earn", EffectType.PlanOnly, e => e.AddEffect("gold", op, operand));
            return builder.Build();
        }

        private static WorldState State(string key, WorldValue value)
        {
            var state = new WorldState();
            state.Set(key, value);
            return state;
        }

        private static void PlanOnce(NativeDomain domain, NativeTaskRef root, WorldValue? gold)
        {
            using var state = new NativeWorldState(domain);
            if (gold.HasValue)
            {
                state.Set(0, gold.Value);
            }

            using var planner = new NativePlanner(domain);
            planner.Plan(state, new[] { root });
        }

        private static string MessageOf(Action call)
        {
            try
            {
                call();
            }
            catch (Exception exception)
            {
                return exception.Message;
            }

            return null;
        }
    }
}
