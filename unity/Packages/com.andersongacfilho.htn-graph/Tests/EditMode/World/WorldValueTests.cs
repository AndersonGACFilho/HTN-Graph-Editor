namespace HtnGraph.Tests.World
{
    using System;
    using System.Globalization;
    using System.Threading;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of WorldValue construction, accessors, equality, hashing and text.</summary>
    public class WorldValueTests
    {
        /// <summary>default(WorldValue) is Bool false.</summary>
        [Test]
        public void Default_NewStruct_IsBoolFalse()
        {
            Assert.That(default(WorldValue), Is.EqualTo(WorldValue.FromBool(false)));
        }

        /// <summary>A null string is rejected.</summary>
        [Test]
        public void FromString_Null_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => WorldValue.FromString(null));
        }

        /// <summary>An int converts to an Int value.</summary>
        [Test]
        public void ImplicitInt_FromInt32_HasIntKind()
        {
            WorldValue value = 3;

            Assert.That(value.Kind, Is.EqualTo(WorldValueKind.Int));
        }

        /// <summary>A double converts to a Float value.</summary>
        [Test]
        public void ImplicitDouble_FromDouble_HasFloatKind()
        {
            WorldValue value = 3.5;

            Assert.That(value.Kind, Is.EqualTo(WorldValueKind.Float));
        }

        /// <summary>A float widens to the double of the same bits.</summary>
        [Test]
        public void ImplicitFloat_FromSingle_WidensToDouble()
        {
            WorldValue value = 0.1f;

            Assert.That(value.AsFloat(), Is.EqualTo((double)0.1f));
        }

        /// <summary>A Bool is not a number.</summary>
        [Test]
        public void IsNumber_Bool_IsFalse()
        {
            Assert.That(WorldValue.FromBool(true).IsNumber, Is.False);
        }

        /// <summary>Reading an Int from a Float fails.</summary>
        [Test]
        public void AsInt_OnFloat_ThrowsInvalidOperationException()
        {
            Assert.Throws<InvalidOperationException>(() => WorldValue.FromFloat(1.0).AsInt());
        }

        /// <summary>An Int converts to a double.</summary>
        [Test]
        public void ToDouble_OnInt_ReturnsDouble()
        {
            Assert.That(WorldValue.FromInt(7).ToDouble(), Is.EqualTo(7.0));
        }

        /// <summary>Strict equality keeps Int and Float apart.</summary>
        [Test]
        public void Equals_IntAndFloatSameNumber_IsFalse()
        {
            Assert.That(WorldValue.FromInt(1).Equals(WorldValue.FromFloat(1.0)), Is.False);
        }

        /// <summary>Strict equality treats NaN as equal to NaN.</summary>
        [Test]
        public void Equals_NaNAndNaN_IsTrue()
        {
            Assert.That(WorldValue.FromFloat(double.NaN).Equals(WorldValue.FromFloat(double.NaN)), Is.True);
        }

        /// <summary>Both zeros hash alike, as they are equal.</summary>
        [Test]
        public void GetHashCode_PositiveAndNegativeZero_AreEqual()
        {
            Assert.That(
                WorldValue.FromFloat(-0.0).GetHashCode(),
                Is.EqualTo(WorldValue.FromFloat(0.0).GetHashCode()));
        }

        /// <summary>An integral Float prints with ".0".</summary>
        [Test]
        public void ToString_IntegralFloat_AppendsPointZero()
        {
            Assert.That(WorldValue.FromFloat(2.0).ToString(), Is.EqualTo("2.0"));
        }

        /// <summary>The decimal separator is a dot under a culture that uses a comma.</summary>
        [Test]
        public void ToString_UnderPortugueseCulture_UsesDot()
        {
            var previous = Thread.CurrentThread.CurrentCulture;
            string text;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("pt-BR");
                text = WorldValue.FromFloat(0.5).ToString();
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }

            Assert.That(text, Is.EqualTo("0.5"));
        }

        /// <summary>Positive infinity prints as Infinity.</summary>
        [Test]
        public void ToString_PositiveInfinity_IsInfinity()
        {
            Assert.That(WorldValue.FromFloat(double.PositiveInfinity).ToString(), Is.EqualTo("Infinity"));
        }
    }
}
