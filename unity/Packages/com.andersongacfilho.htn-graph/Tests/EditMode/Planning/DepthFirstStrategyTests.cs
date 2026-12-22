namespace HtnGraph.Tests.Planning
{
    using System;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the declaration-order strategy.</summary>
    public class DepthFirstStrategyTests
    {
        /// <summary>The result is the very list received.</summary>
        [Test]
        public void OrderMethods_ThreeMethods_ReturnsSameInstance()
        {
            var compound = TestDomains.CompoundWithMethods(3);
            var methods = TestDomains.Methods(compound);

            Assert.That(new DepthFirstStrategy().OrderMethods(compound, methods, 0, new WorldState()), Is.SameAs(methods));
        }

        /// <summary>An empty input gives an empty result.</summary>
        [Test]
        public void OrderMethods_EmptyList_ReturnsEmpty()
        {
            var compound = TestDomains.CompoundWithMethods(0);

            Assert.That(new DepthFirstStrategy().OrderMethods(compound, new Method[0], 0, new WorldState()), Is.Empty);
        }

        /// <summary>A null task is rejected.</summary>
        [Test]
        public void OrderMethods_NullTask_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new DepthFirstStrategy().OrderMethods(null, new Method[0], 0, new WorldState()));
        }
    }
}
