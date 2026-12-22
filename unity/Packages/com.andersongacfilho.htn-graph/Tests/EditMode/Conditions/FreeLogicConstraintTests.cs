namespace HtnGraph.Tests.Conditions
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of free-logic constraints (#59).</summary>
    public class FreeLogicConstraintTests
    {
        private static readonly Func<IReadOnlyWorldState, bool> Always = state => true;

        /// <summary>The compiler fills the caller's line.</summary>
        [Test]
        public void Custom_CalledWithoutLocation_CapturesCallerLine()
        {
            var constraint = Constraint.Custom("Has A or B", Always); var line = Line();

            Assert.That(constraint.Origin.SourceLine, Is.EqualTo(line));
        }

        /// <summary>The compiler fills the caller's file.</summary>
        [Test]
        public void Custom_CalledWithoutLocation_CapturesCallerFile()
        {
            Assert.That(Constraint.Custom("Has A or B", Always).Origin.SourceFile, Does.EndWith("FreeLogicConstraintTests.cs"));
        }

        /// <summary>A blank name is rejected.</summary>
        [Test]
        public void Custom_BlankName_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => Constraint.Custom(" ", Always));
        }

        /// <summary>A null check is rejected.</summary>
        [Test]
        public void Custom_NullCheck_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => Constraint.Custom("x", null));
        }

        /// <summary>Free logic is opaque.</summary>
        [Test]
        public void Custom_Always_IsOpaque()
        {
            Assert.That(Constraint.Custom("x", Always).IsOpaque, Is.True);
        }

        /// <summary>Free logic shows no conditions.</summary>
        [Test]
        public void Custom_Always_HasNoConditions()
        {
            Assert.That(Constraint.Custom("x", Always).Conditions, Is.Empty);
        }

        /// <summary>A class constraint takes the instance's name.</summary>
        [Test]
        public void FromClass_Instance_UsesInstanceName()
        {
            Assert.That(Constraint.FromClass(new LowHealth()).Name, Is.EqualTo("Low Health"));
        }

        /// <summary>The name is read once.</summary>
        [Test]
        public void FromClass_NameChangedAfterWrapping_KeepsFirstName()
        {
            var logic = new RenamableConstraint();
            var constraint = Constraint.FromClass(logic);
            logic.CurrentName = "Second";

            Assert.That(constraint.Name, Is.EqualTo("First"));
        }

        /// <summary>A class with a blank name is rejected.</summary>
        [Test]
        public void FromClass_BlankName_ThrowsArgumentException()
        {
            Assert.That(() => Constraint.FromClass(new BlankConstraint()), Throws.ArgumentException.With.Message.StartsWith("Constraint class 'HtnGraph.Tests.BlankConstraint' has an empty Name"));
        }

        /// <summary>The origin names the subclass.</summary>
        [Test]
        public void FromClass_Instance_OriginNamesSubclass()
        {
            Assert.That(Constraint.FromClass(new LowHealth()).Origin.LogicType, Is.EqualTo(typeof(LowHealth)));
        }

        /// <summary>A true check holds.</summary>
        [Test]
        public void IsSatisfied_CheckReturnsTrue_ReturnsTrue()
        {
            Assert.That(Constraint.Custom("x", Always).IsSatisfied(new WorldState()), Is.True);
        }

        /// <summary>A false check fails.</summary>
        [Test]
        public void IsSatisfied_CheckReturnsFalse_ReturnsFalse()
        {
            Assert.That(Constraint.Custom("x", s => false).IsSatisfied(new WorldState()), Is.False);
        }

        /// <summary>The check receives the state passed in.</summary>
        [Test]
        public void IsSatisfied_CheckReceivesSameState_IsTrue()
        {
            var state = new WorldState();
            IReadOnlyWorldState received = null;
            Constraint.Custom("x", s => { received = s; return true; }).IsSatisfied(state);

            Assert.That(ReferenceEquals(received, state), Is.True);
        }

        /// <summary>Writing through a cast is caught.</summary>
        [Test]
        public void IsSatisfied_CheckWritesThroughCast_ThrowsInvalidOperationException()
        {
            var constraint = Constraint.Custom("Sneaky", s => { ((WorldState)s).Set("x", 1); return true; });

            Assert.That(() => constraint.IsSatisfied(new WorldState()), Throws.InvalidOperationException.With.Message.StartsWith("Free-logic constraint 'Sneaky' (lambda at FreeLogicConstraintTests.cs:"));
        }

        /// <summary>The logic's exception propagates unchanged.</summary>
        [Test]
        public void IsSatisfied_CheckThrows_PropagatesSameException()
        {
            var thrown = new FormatException("boom");

            Assert.That(() => Constraint.Custom("x", s => throw thrown).IsSatisfied(new WorldState()), Throws.Exception.SameAs(thrown));
        }

        /// <summary>A failing custom constraint gives one opaque entry.</summary>
        [Test]
        public void FindUnsatisfied_FailingCustom_ReturnsOneOpaqueEntry()
        {
            var entries = Constraint.Custom("x", s => false).FindUnsatisfied(new WorldState());

            Assert.That((entries.Count, entries[0].IsOpaque), Is.EqualTo((1, true)));
        }

        /// <summary>The opaque entry has no condition.</summary>
        [Test]
        public void FindUnsatisfied_FailingCustom_EntryHasNullCondition()
        {
            Assert.That(Constraint.Custom("x", s => false).FindUnsatisfied(new WorldState())[0].Condition, Is.Null);
        }

        /// <summary>A holding custom constraint reports nothing.</summary>
        [Test]
        public void FindUnsatisfied_HoldingCustom_ReturnsEmpty()
        {
            Assert.That(Constraint.Custom("x", Always).FindUnsatisfied(new WorldState()), Is.Empty);
        }

        /// <summary>Free logic never equals data.</summary>
        [Test]
        public void Equals_CustomAndDataSameName_IsFalse()
        {
            Assert.That(Constraint.Custom("x", Always).Equals(new Constraint("x")), Is.False);
        }

        /// <summary>One delegate and one call site are one constraint.</summary>
        [Test]
        public void Equals_SameDelegateSameName_IsTrue()
        {
            var first = Make(Always);

            Assert.That(first.Equals(Make(Always)), Is.True);
        }

        /// <summary>Capturing lambdas have different targets.</summary>
        [Test]
        public void Equals_TwoCapturingLambdasSameName_IsFalse()
        {
            Assert.That(Below(20).Equals(Below(50)), Is.False);
        }

        /// <summary>Two instances of a class are equal by default.</summary>
        [Test]
        public void Equals_TwoInstancesSameClass_IsTrue()
        {
            Assert.That(Constraint.FromClass(new LowHealth()).Equals(Constraint.FromClass(new LowHealth())), Is.True);
        }

        /// <summary>A subclass's Equals override decides.</summary>
        [Test]
        public void Equals_SubclassOverridingEquals_UsesOverride()
        {
            Assert.That(Constraint.FromClass(new HealthBelow(20)).Equals(Constraint.FromClass(new HealthBelow(50))), Is.False);
        }

        private static int Line([System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            return line;
        }

        private static Constraint Make(Func<IReadOnlyWorldState, bool> check)
        {
            return Constraint.Custom("x", check);
        }

        private static Constraint Below(double threshold)
        {
            return Constraint.Custom("Health Below", s => s.TryGetValue("Health", out var health) && health.ToDouble() < threshold);
        }
    }
}
