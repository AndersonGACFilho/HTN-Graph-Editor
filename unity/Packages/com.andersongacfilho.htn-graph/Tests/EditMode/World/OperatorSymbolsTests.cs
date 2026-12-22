namespace HtnGraph.Tests.World
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the mapping between operators and the spec's symbols.</summary>
    public class OperatorSymbolsTests
    {
        /// <summary>FloorDivide is //.</summary>
        [Test]
        public void ToSymbol_FloorDivide_ReturnsDoubleSlash()
        {
            Assert.That(OperatorSymbols.ToSymbol(EffectOperator.FloorDivide), Is.EqualTo("//"));
        }

        /// <summary>Not is "not".</summary>
        [Test]
        public void ToSymbol_Not_ReturnsNot()
        {
            Assert.That(OperatorSymbols.ToSymbol(EffectOperator.Not), Is.EqualTo("not"));
        }

        /// <summary>NotEqual is !=.</summary>
        [Test]
        public void ToSymbol_NotEqual_ReturnsBangEquals()
        {
            Assert.That(OperatorSymbols.ToSymbol(ConditionOperator.NotEqual), Is.EqualTo("!="));
        }

        /// <summary>** parses as Power.</summary>
        [Test]
        public void TryParseEffect_DoubleStar_ReturnsPower()
        {
            OperatorSymbols.TryParseEffect("**", out var op);

            Assert.That(op, Is.EqualTo(EffectOperator.Power));
        }

        /// <summary>+ is not a condition operator.</summary>
        [Test]
        public void TryParseCondition_Plus_ReturnsFalse()
        {
            Assert.That(OperatorSymbols.TryParseCondition("+", out _), Is.False);
        }

        /// <summary>null is not a condition operator.</summary>
        [Test]
        public void TryParseCondition_Null_ReturnsFalse()
        {
            Assert.That(OperatorSymbols.TryParseCondition(null, out _), Is.False);
        }

        /// <summary>An operator outside the enum has no symbol.</summary>
        [Test]
        public void ToSymbol_UndefinedOperator_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => OperatorSymbols.ToSymbol((EffectOperator)99));
        }
    }
}
