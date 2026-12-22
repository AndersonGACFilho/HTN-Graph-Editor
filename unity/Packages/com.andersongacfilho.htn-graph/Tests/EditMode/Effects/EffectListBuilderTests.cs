namespace HtnGraph.Tests.Effects
{
    using System;
    using System.Linq;
    using HtnGraph.Effects;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the fluent effect builder, one method per operator.</summary>
    public class EffectListBuilderTests
    {
        /// <summary>Set adds "=".</summary>
        [Test]
        public void Set_Called_AddsSetEffect()
        {
            Assert.That(Single(b => b.Set("a", 1)).Operator, Is.EqualTo(EffectOperator.Set));
        }

        /// <summary>Add adds "+".</summary>
        [Test]
        public void Add_Called_AddsAddEffect()
        {
            Assert.That(Single(b => b.Add("a", 1)).Operator, Is.EqualTo(EffectOperator.Add));
        }

        /// <summary>Subtract adds "-".</summary>
        [Test]
        public void Subtract_Called_AddsSubtractEffect()
        {
            Assert.That(Single(b => b.Subtract("a", 1)).Operator, Is.EqualTo(EffectOperator.Subtract));
        }

        /// <summary>Multiply adds "*".</summary>
        [Test]
        public void Multiply_Called_AddsMultiplyEffect()
        {
            Assert.That(Single(b => b.Multiply("a", 2)).Operator, Is.EqualTo(EffectOperator.Multiply));
        }

        /// <summary>Divide adds "/".</summary>
        [Test]
        public void Divide_Called_AddsDivideEffect()
        {
            Assert.That(Single(b => b.Divide("a", 2)).Operator, Is.EqualTo(EffectOperator.Divide));
        }

        /// <summary>Modulo adds "%".</summary>
        [Test]
        public void Modulo_Called_AddsModuloEffect()
        {
            Assert.That(Single(b => b.Modulo("a", 2)).Operator, Is.EqualTo(EffectOperator.Modulo));
        }

        /// <summary>Power adds "**".</summary>
        [Test]
        public void Power_Called_AddsPowerEffect()
        {
            Assert.That(Single(b => b.Power("a", 2)).Operator, Is.EqualTo(EffectOperator.Power));
        }

        /// <summary>FloorDivide adds "//".</summary>
        [Test]
        public void FloorDivide_Called_AddsFloorDivideEffect()
        {
            Assert.That(Single(b => b.FloorDivide("a", 2)).Operator, Is.EqualTo(EffectOperator.FloorDivide));
        }

        /// <summary>Not adds "not".</summary>
        [Test]
        public void Not_Called_AddsNotEffect()
        {
            Assert.That(Single(b => b.Not("a")).Operator, Is.EqualTo(EffectOperator.Not));
        }

        /// <summary>A Default given to Add is stored.</summary>
        [Test]
        public void Add_WithDefault_StoresDefault()
        {
            Assert.That(Single(b => b.Add("Ammo", -1, @default: 10)).Default, Is.EqualTo(WorldValue.FromInt(10)));
        }

        /// <summary>A null effect is rejected.</summary>
        [Test]
        public void AddEffect_Null_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new EffectListBuilder().AddEffect(null));
        }

        /// <summary>A snapshot does not change with later additions.</summary>
        [Test]
        public void ToList_LaterAddition_DoesNotChangeSnapshot()
        {
            var builder = new EffectListBuilder().Set("a", 1);
            var snapshot = builder.ToList();
            builder.Set("b", 2);

            Assert.That(snapshot.Count, Is.EqualTo(1));
        }

        private static Effect Single(Action<EffectListBuilder> add)
        {
            var builder = new EffectListBuilder();
            add(builder);
            return builder.ToList().Single();
        }
    }
}
