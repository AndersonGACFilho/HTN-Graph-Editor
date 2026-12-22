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
            using var domain = new NativeDomain();
            var earn = EarnGold(domain, EffectOperator.Add, WorldValue.FromInt(1));

            Assert.That(() => PlanOnce(domain, earn, null), Throws.TypeOf<MissingWorldKeyException>());
        }

        /// <summary>The missing-key error carries the C# core's message.</summary>
        [Test]
        public void Plan_AddOnMissingKey_UsesTheMessageOf()
        {
            using var domain = new NativeDomain();
            var earn = EarnGold(domain, EffectOperator.Add, WorldValue.FromInt(1));
            var expected = new MissingWorldKeyException("gold", EffectOperator.Add).Message;

            Assert.That(() => PlanOnce(domain, earn, null), Throws.Exception.With.Message.EqualTo(expected));
        }

        /// <summary>An Int overflow carries the C# core's exception and message.</summary>
        [Test]
        public void Plan_IntOverflow_UsesTheMessageOf()
        {
            using var domain = new NativeDomain();
            var earn = EarnGold(domain, EffectOperator.Add, WorldValue.FromInt(1));
            var expected = MessageOf(() => WorldValue.Apply(WorldValue.FromInt(long.MaxValue), EffectOperator.Add, WorldValue.FromInt(1)));

            Assert.That(() => PlanOnce(domain, earn, WorldValue.FromInt(long.MaxValue)), Throws.TypeOf<OverflowException>().With.Message.EqualTo(expected));
        }

        /// <summary>Arithmetic on a Bool carries the C# core's exception and message.</summary>
        [Test]
        public void Plan_AddOnBool_UsesTheMessageOf()
        {
            using var domain = new NativeDomain();
            var earn = EarnGold(domain, EffectOperator.Subtract, WorldValue.FromInt(1));
            var expected = MessageOf(() => WorldValue.Apply(WorldValue.FromBool(true), EffectOperator.Subtract, WorldValue.FromInt(1)));

            Assert.That(() => PlanOnce(domain, earn, WorldValue.FromBool(true)), Throws.TypeOf<WorldValueException>().With.Message.EqualTo(expected));
        }

        /// <summary>An ordering condition on a Bool carries the C# core's exception and message.</summary>
        [Test]
        public void Plan_GreaterOnBool_UsesTheMessageOf()
        {
            using var domain = new NativeDomain();
            var gold = domain.InternKey("gold");
            var spend = domain.AddPrimitive("spend");
            domain.AddPrimitiveCondition(spend, gold, ConditionOperator.Greater, WorldValue.FromInt(0));
            var expected = MessageOf(() => WorldValue.Compare(WorldValue.FromBool(true), ConditionOperator.Greater, WorldValue.FromInt(0)));

            Assert.That(() => PlanOnce(domain, spend, WorldValue.FromBool(true)), Throws.TypeOf<WorldValueException>().With.Message.EqualTo(expected));
        }

        /// <summary>A division by zero in an effect carries the C# core's exception and message.</summary>
        [Test]
        public void Plan_DivideByZeroEffect_UsesTheMessageOf()
        {
            using var domain = new NativeDomain();
            var earn = EarnGold(domain, EffectOperator.Divide, WorldValue.FromInt(0));
            var expected = MessageOf(() => WorldValue.Apply(WorldValue.FromInt(1), EffectOperator.Divide, WorldValue.FromInt(0)));

            Assert.That(() => PlanOnce(domain, earn, WorldValue.FromInt(1)), Throws.TypeOf<DivideByZeroException>().With.Message.EqualTo(expected));
        }

        /// <summary>A String written at run time equals the domain's literal of the same text.</summary>
        [Test]
        public void Plan_StringConditionOnRuntimeText_PlansTheTask()
        {
            using var domain = new NativeDomain();
            var role = domain.InternKey("role");
            var patrol = domain.AddPrimitive("patrol");
            domain.AddPrimitiveCondition(patrol, role, ConditionOperator.Equal, WorldValue.FromString("guard"));
            using var state = new NativeWorldState(domain);
            state.Set(role, WorldValue.FromString("gu" + "ard"));
            using var planner = new NativePlanner(domain);

            Assert.That(planner.Plan(state, new[] { patrol }), Is.True);
        }

        /// <summary>A failing second root keeps the first root's plan.</summary>
        [Test]
        public void Plan_FailingSecondRoot_CountsOnePlannedRoot()
        {
            using var domain = new NativeDomain();
            var flag = domain.InternKey("flag");
            var set = domain.AddPrimitive("set");
            domain.AddPrimitiveEffect(set, flag, EffectOperator.Set, WorldValue.FromBool(true));
            var needsUnset = domain.AddPrimitive("needs_unset");
            domain.AddPrimitiveCondition(needsUnset, flag, ConditionOperator.Equal, WorldValue.FromBool(false));
            using var state = new NativeWorldState(domain);
            using var planner = new NativePlanner(domain);
            planner.Plan(state, new[] { set, needsUnset });

            Assert.That(planner.PlannedRoots, Is.EqualTo(1));
        }

        private static int EarnGold(NativeDomain domain, EffectOperator op, WorldValue operand)
        {
            var gold = domain.InternKey("gold");
            var earn = domain.AddPrimitive("earn");
            domain.AddPrimitiveEffect(earn, gold, op, operand);
            return earn;
        }

        private static void PlanOnce(NativeDomain domain, int root, WorldValue? gold)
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
