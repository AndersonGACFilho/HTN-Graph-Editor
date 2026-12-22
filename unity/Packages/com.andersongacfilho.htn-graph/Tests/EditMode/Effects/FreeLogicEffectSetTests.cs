namespace HtnGraph.Tests.Effects
{
    using System;
    using HtnGraph.Effects;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of free-logic effect sets (#59).</summary>
    public class FreeLogicEffectSetTests
    {
        /// <summary>The compiler fills the caller's line.</summary>
        [Test]
        public void Custom_CalledWithoutLocation_CapturesCallerLine()
        {
            var set = EffectSet.Custom("Has C", EffectType.PlanOnly, s => s.Set("HasC", true)); var line = Line();

            Assert.That(set.Origin.SourceLine, Is.EqualTo(line));
        }

        /// <summary>An undefined type is rejected.</summary>
        [Test]
        public void Custom_UndefinedType_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => EffectSet.Custom("x", (EffectType)9, s => { }));
        }

        /// <summary>A null apply is rejected.</summary>
        [Test]
        public void Custom_NullApply_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => EffectSet.Custom("x", EffectType.PlanOnly, null));
        }

        /// <summary>Free logic is opaque.</summary>
        [Test]
        public void Custom_Always_IsOpaque()
        {
            Assert.That(EffectSet.Custom("x", EffectType.PlanOnly, s => { }).IsOpaque, Is.True);
        }

        /// <summary>A class set takes the instance's type.</summary>
        [Test]
        public void FromClass_Instance_UsesInstanceType()
        {
            Assert.That(EffectSet.FromClass(new Heal()).Type, Is.EqualTo(EffectType.PlanAndExecute));
        }

        /// <summary>An undefined class type is rejected.</summary>
        [Test]
        public void FromClass_UndefinedType_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => EffectSet.FromClass(new TypedEffect((EffectType)9)));
        }

        /// <summary>The logic writes its key.</summary>
        [Test]
        public void Apply_CustomSetsKey_WritesKey()
        {
            var state = new WorldState();
            EffectSet.Custom("Has C", EffectType.PlanOnly, s => s.Set("HasC", true)).Apply(state);

            Assert.That(state["HasC"], Is.EqualTo(WorldValue.FromBool(true)));
        }

        /// <summary>Writes inside a trial roll back with it.</summary>
        [Test]
        public void Apply_InsideRolledBackTrial_RestoresState()
        {
            var state = new WorldState();
            using (state.BeginTrial())
            {
                EffectSet.Custom("Has C", EffectType.PlanOnly, s => s.Set("HasC", true)).Apply(state);
            }

            Assert.That(state.ContainsKey("HasC"), Is.False);
        }

        /// <summary>Opening a trial is caught.</summary>
        [Test]
        public void Apply_LogicOpensTrial_ThrowsInvalidOperationException()
        {
            var set = EffectSet.Custom("Leaky", EffectType.PlanOnly, s => s.BeginTrial());

            Assert.That(() => set.Apply(new WorldState()), Throws.InvalidOperationException.With.Message.Contains("'Leaky'").And.Message.Contains("from 0 to 1"));
        }

        /// <summary>Application is not atomic.</summary>
        [Test]
        public void Apply_LogicThrowsAfterWrite_KeepsWrite()
        {
            var state = new WorldState();
            var set = EffectSet.Custom("Half", EffectType.PlanOnly, s => { s.Set("a", 1); throw new FormatException(); });
            try
            {
                set.Apply(state);
            }
            catch (FormatException)
            {
            }

            Assert.That(state.ContainsKey("a"), Is.True);
        }

        /// <summary>A PlanAndExecute class applies at execution.</summary>
        [Test]
        public void AppliesAtExecution_PlanAndExecuteClass_IsTrue()
        {
            Assert.That(EffectSet.FromClass(new Heal()).AppliesAtExecution, Is.True);
        }

        /// <summary>The type takes part in equality.</summary>
        [Test]
        public void Equals_TwoInstancesSameClassDifferentType_IsFalse()
        {
            Assert.That(EffectSet.FromClass(new TypedEffect(EffectType.PlanOnly)).Equals(EffectSet.FromClass(new TypedEffect(EffectType.PlanAndExecute))), Is.False);
        }

        private static int Line([System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            return line;
        }
    }
}
