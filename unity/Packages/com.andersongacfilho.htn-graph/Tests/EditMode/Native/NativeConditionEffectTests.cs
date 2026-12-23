namespace HtnGraph.Tests.Native
{
    using System;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>
    /// Tests of the adapter's constraints and effect sets beyond the parity examples: class origins,
    /// caller capture, the write handle's lifetime, rethrown exceptions and planning with them.
    /// </summary>
    public class NativeConditionEffectTests
    {
        /// <summary>A constraint class's origin names the class.</summary>
        [Test]
        public void AddConstraintClass_Instance_OriginNamesTheClass()
        {
            using var domain = new NativeDomain();
            var constraint = domain.AddConstraintClass(new NativeLowHealth(domain.InternKey("Health")));

            Assert.That(domain.ConstraintAt(constraint).Origin, Is.EqualTo("class " + typeof(NativeLowHealth).FullName));
        }

        /// <summary>A constraint class with a blank name gives the C# core's message, naming the class.</summary>
        [Test]
        public void AddConstraintClass_BlankName_ThrowsTheCoreMessage()
        {
            using var domain = new NativeDomain();

            Assert.That(
                () => domain.AddConstraintClass(new NativeBlankConstraint()),
                Throws.ArgumentException.With.Message.StartsWith("Constraint class '" + typeof(NativeBlankConstraint).FullName + "' has an empty Name"));
        }

        /// <summary>A custom constraint records the caller's line without the caller passing it.</summary>
        [Test]
        public void AddCustomConstraint_CalledWithoutLocation_CapturesCallerLine()
        {
            using var domain = new NativeDomain();
            var constraint = domain.AddCustomConstraint("Has A or B", view => true); var line = Line();

            Assert.That(domain.ConstraintAt(constraint).Origin, Is.EqualTo("lambda at NativeConditionEffectTests.cs:" + line));
        }

        /// <summary>A writer kept after its call refuses to touch the state.</summary>
        [Test]
        public void StateWriter_KeptAfterItsCall_ThrowsInvalidOperationException()
        {
            using var domain = new NativeDomain();
            var key = domain.InternKey("x");
            NativeStateWriter kept = default;
            var set = domain.AddCustomEffectSet("Keep", EffectType.PlanOnly, writer => kept = writer);
            using var state = new NativeWorldState(domain);
            state.ApplyEffectSet(set);

            Assert.That(() => kept.Set(key, 1), Throws.InvalidOperationException);
        }

        /// <summary>An exception a custom constraint throws comes back as the same object.</summary>
        [Test]
        public void IsSatisfied_CustomThrows_RethrowsTheSameException()
        {
            var thrown = new FormatException("boom");
            using var domain = new NativeDomain();
            var constraint = domain.AddCustomConstraint("x", view => throw thrown);
            using var state = new NativeWorldState(domain);

            Assert.That(() => state.IsSatisfied(constraint), Throws.Exception.SameAs(thrown));
        }

        /// <summary>An exception a custom effect set throws comes back as the same object.</summary>
        [Test]
        public void ApplyEffectSet_CustomThrows_RethrowsTheSameException()
        {
            var thrown = new FormatException("boom");
            using var domain = new NativeDomain();
            var set = domain.AddCustomEffectSet("x", EffectType.PlanOnly, writer => throw thrown);
            using var state = new NativeWorldState(domain);

            Assert.That(() => state.ApplyEffectSet(set), Throws.Exception.SameAs(thrown));
        }

        /// <summary>The writer reads back what the effect set wrote during its call.</summary>
        [Test]
        public void StateWriter_SetThenTryGet_ReadsTheValue()
        {
            using var domain = new NativeDomain();
            var key = domain.InternKey("x");
            WorldValue seen = default;
            var set = domain.AddCustomEffectSet("Echo", EffectType.PlanOnly, writer =>
            {
                writer.Set(key, "guard");
                writer.TryGet(key, out seen);
            });
            using var state = new NativeWorldState(domain);
            state.ApplyEffectSet(set);

            Assert.That(seen, Is.EqualTo(WorldValue.FromString("guard")));
        }

        /// <summary>A planned custom effect set's write is seen by a later precondition, and the given state stays unchanged.</summary>
        [Test]
        public void Plan_CustomEffectSet_IsSeenByLaterPreconditions()
        {
            using var builder = new NativeDomainBuilder("D");
            var armed = builder.InternKey("armed");
            builder.AddCustomEffectSet("Arm", EffectType.PlanAndExecute, writer => writer.Set(armed, true));
            var work = builder.Compound("Work").Method("Go");
            work.Action("arm").Effect("Arm");
            work.Action("shoot").Condition("Armed", c => c.Is("armed", true));
            using var domain = builder.Build();
            using var state = new NativeWorldState(domain);
            using var planner = new NativePlanner(domain);
            var roots = new[] { NativeTasks.Primitive(domain, "arm"), NativeTasks.Primitive(domain, "shoot") };

            Assert.That(planner.Plan(state, roots) && state.Count == 0, Is.True);
        }

        /// <summary>An exception a planned custom effect set throws is rethrown by Plan as the same object.</summary>
        [Test]
        public void Plan_ThrowingEffectSet_RethrowsTheSameException()
        {
            var thrown = new InvalidOperationException("jammed");
            using var builder = new NativeDomainBuilder("D");
            builder.AddCustomEffectSet("Arm", EffectType.PlanOnly, writer => throw thrown);
            builder.Compound("Work").Method("Go").Action("arm").Effect("Arm");
            using var domain = builder.Build();
            using var state = new NativeWorldState(domain);
            using var planner = new NativePlanner(domain);

            Assert.That(() => planner.Plan(state, new[] { NativeTasks.Primitive(domain, "arm") }), Throws.Exception.SameAs(thrown));
        }

        /// <summary>A report entry of a present key carries the value the state held.</summary>
        [Test]
        public void FindUnsatisfied_PresentKey_ReportsTheActualValue()
        {
            using var domain = new NativeDomain();
            var constraint = domain.AddConstraint("Is Bob", c => c.Is("Name", "Bob"));
            using var state = new NativeWorldState(domain);
            state.Set(domain.InternKey("Name"), "Al");

            Assert.That(state.FindUnsatisfied(new[] { constraint })[0].Actual, Is.EqualTo(WorldValue.FromString("Al")));
        }

        /// <summary>The conditions read back from the native core equal the C# core's.</summary>
        [Test]
        public void ConstraintAt_DataConstraint_ReadsBackTheConditions()
        {
            using var domain = new NativeDomain();
            var constraint = domain.AddConstraint("Can Shoot", c => c.Greater("Ammo", 0).IsNot("Reloading", true));
            var expected = HtnGraph.Conditions.Constraint.Named("Can Shoot", c => c.Greater("Ammo", 0).IsNot("Reloading", true)).Conditions;

            Assert.That(domain.ConstraintAt(constraint).Conditions, Is.EqualTo(expected));
        }

        /// <summary>The effects read back from the native core equal the C# core's, defaults included.</summary>
        [Test]
        public void EffectSetAt_DataSet_ReadsBackTheEffects()
        {
            using var domain = new NativeDomain();
            var set = domain.AddEffectSet("Shoot", EffectType.PlanAndExecute, e => e.Add("Ammo", -1, 10).Not("WeaponReady"));
            var expected = EffectSet.Named("Shoot", EffectType.PlanAndExecute, e => e.Add("Ammo", -1, 10).Not("WeaponReady")).Effects;

            Assert.That(domain.EffectSetAt(set).Effects, Is.EqualTo(expected));
        }

        private static int Line([System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            return line;
        }
    }
}
