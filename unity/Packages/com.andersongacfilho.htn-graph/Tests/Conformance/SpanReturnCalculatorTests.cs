namespace HtnGraph.Tests.Conformance
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using NUnit.Framework;

    /// <summary>Tests of the port of the spec's method returns.</summary>
    public class SpanReturnCalculatorTests
    {
        /// <summary>A span ending beyond the rewards is incomplete.</summary>
        [Test]
        public void Compute_SpanBeyondRewards_IsIncomplete()
        {
            var returns = SpanReturnCalculator.Compute(new[] { 1.0, 2.0 }, new[] { Record(1, 3) });

            Assert.That(returns.Single().Complete, Is.False);
        }

        /// <summary>A span starting at the reward count is omitted.</summary>
        [Test]
        public void Compute_SpanNotReached_IsOmitted()
        {
            Assert.That(SpanReturnCalculator.Compute(new[] { 1.0, 2.0 }, new[] { Record(2, 3) }), Is.Empty);
        }

        /// <summary>An empty span at the end is complete with value 0.</summary>
        [Test]
        public void Compute_EmptySpanAtEnd_IsCompleteWithZero()
        {
            var single = SpanReturnCalculator.Compute(new[] { 1.0, 2.0 }, new[] { Record(2, 2) }).Single();

            Assert.That((single.Value, single.Complete), Is.EqualTo((0.0, true)));
        }

        /// <summary>A span discounts from its own start: 1 + 0.99 * 2.</summary>
        [Test]
        public void Compute_NestedSpan_DiscountsFromItsOwnStart()
        {
            var single = SpanReturnCalculator.Compute(new[] { 1.0, 2.0 }, new[] { Record(0, 4) }).Single();

            Assert.That(single.Value, Is.EqualTo(2.98).Within(1e-9));
        }

        private static MethodDecomposition Record(int start, int end)
        {
            var compound = new CompoundTask("deliver", "Deliver");
            var method = new Method("deliver.by_road", "By road", new Constraint[0], new ITask[0]);
            compound.AddMethod(method);
            return new MethodDecomposition(method, compound, start, end, 0, new List<Method> { method }, new List<Method>());
        }
    }
}
