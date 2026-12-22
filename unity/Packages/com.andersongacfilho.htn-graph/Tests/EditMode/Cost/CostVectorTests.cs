namespace HtnGraph.Tests.Cost
{
    using HtnGraph.Cost;
    using NUnit.Framework;

    /// <summary>Tests of the immutable cost vector.</summary>
    public class CostVectorTests
    {
        /// <summary>Adding vectors of different lengths throws.</summary>
        [Test]
        public void Add_DifferentLengths_ThrowsArgumentException()
        {
            Assert.That(
                () => new CostVector(new[] { 1.0 }).Add(new CostVector(new[] { 1.0, 2.0 })),
                Throws.ArgumentException.With.Message.StartsWith("Cost vectors have different lengths: 1 and 2."));
        }

        /// <summary>A NaN component is rejected.</summary>
        [Test]
        public void Constructor_NaNComponent_ThrowsArgumentException()
        {
            Assert.That(
                () => new CostVector(new[] { 1.0, double.NaN }),
                Throws.ArgumentException.With.Message.StartsWith("Cost component 1 is not finite: NaN."));
        }

        /// <summary>A vector never dominates an equal one.</summary>
        [Test]
        public void Dominates_EqualVectors_ReturnsFalse()
        {
            Assert.That(new CostVector(new[] { 1.0, 2.0 }).Dominates(new CostVector(new[] { 1.0, 2.0 })), Is.False);
        }

        /// <summary>Better in one component and equal in the other dominates.</summary>
        [Test]
        public void Dominates_BetterInOneEqualInOther_ReturnsTrue()
        {
            Assert.That(new CostVector(new[] { 1.0, 2.0 }).Dominates(new CostVector(new[] { 1.0, 3.0 })), Is.True);
        }

        /// <summary>A trade-off dominates neither way.</summary>
        [Test]
        public void Dominates_TradeOff_ReturnsFalse()
        {
            Assert.That(new CostVector(new[] { 1.0, 4.0 }).Dominates(new CostVector(new[] { 2.0, 3.0 })), Is.False);
        }

        /// <summary>ToReturn negates every component.</summary>
        [Test]
        public void ToReturn_NegatesEveryComponent()
        {
            Assert.That(new CostVector(new[] { 1.5, -2.0 }).ToReturn().ToArray(), Is.EqualTo(new[] { -1.5, 2.0 }));
        }

        /// <summary>The vector copies its source.</summary>
        [Test]
        public void Constructor_SourceListModifiedAfterward_VectorUnchanged()
        {
            var source = new[] { 1.0, 2.0 };
            var vector = new CostVector(source);
            source[0] = 9.0;

            Assert.That(vector[0], Is.EqualTo(1.0));
        }

        /// <summary>The text uses the invariant round-trip format.</summary>
        [Test]
        public void ToString_TwoComponents_FormatsInvariant()
        {
            Assert.That(new CostVector(new[] { 1.5, 0.1 }).ToString(), Is.EqualTo("(1.5, 0.1)"));
        }
    }
}
