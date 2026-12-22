namespace HtnGraph.Tests.Planning
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the seeded random strategy.</summary>
    public class RandomStrategyTests
    {
        /// <summary>The same seed and calls give the same orders.</summary>
        [Test]
        public void OrderMethods_SameSeedSameCalls_ReturnsSameOrders()
        {
            Assert.That(Orders(new RandomStrategy(42), 5, 20), Is.EqualTo(Orders(new RandomStrategy(42), 5, 20)));
        }

        /// <summary>Different seeds differ at least once within twenty calls.</summary>
        [Test]
        public void OrderMethods_DifferentSeeds_ProducesADifferentOrderWithinTwentyCalls()
        {
            Assert.That(Orders(new RandomStrategy(1), 5, 20), Is.Not.EqualTo(Orders(new RandomStrategy(2), 5, 20)));
        }

        /// <summary>Equal scores keep the declaration order.</summary>
        [Test]
        public void OrderMethods_EqualScores_KeepsDeclarationOrder()
        {
            Assert.That(Order(new RandomStrategy(new ScriptedRandom(0.5)), 3), Is.EqualTo(new[] { "pick.m0", "pick.m1", "pick.m2" }));
        }

        /// <summary>Lower scores come first: 0.9, 0.1, 0.5 gives second, third, first.</summary>
        [Test]
        public void OrderMethods_LowerScoreFirst_SortsAscending()
        {
            Assert.That(Order(new RandomStrategy(new ScriptedRandom(0.9, 0.1, 0.5)), 3), Is.EqualTo(new[] { "pick.m1", "pick.m2", "pick.m0" }));
        }

        /// <summary>Three methods draw three values.</summary>
        [Test]
        public void OrderMethods_ThreeMethods_DrawsThreeValues()
        {
            var random = new ScriptedRandom(0.5);
            Order(new RandomStrategy(random), 3);

            Assert.That(random.Calls, Is.EqualTo(3));
        }

        /// <summary>No methods draw nothing.</summary>
        [Test]
        public void OrderMethods_EmptyList_DrawsNothing()
        {
            var random = new ScriptedRandom(0.5);
            Order(new RandomStrategy(random), 0);

            Assert.That(random.Calls, Is.EqualTo(0));
        }

        /// <summary>Every result is a permutation of the input.</summary>
        [Test]
        public void OrderMethods_AnyInput_ReturnsPermutationOfInput()
        {
            var compound = TestDomains.CompoundWithMethods(5);
            var methods = TestDomains.Methods(compound);
            var strategy = new RandomStrategy(3);
            var allPermutations = Enumerable.Range(0, 100)
                .All(_ => IsPermutation(strategy.OrderMethods(compound, methods, 0, new WorldState()), methods));

            Assert.That(allPermutations, Is.True);
        }

        /// <summary>Over 10,000 calls with three methods and seed 7, each comes first 30% to 37% of the time.</summary>
        [Test]
        public void OrderMethods_ManyCalls_FirstPositionIsUniform()
        {
            var compound = TestDomains.CompoundWithMethods(3);
            var methods = TestDomains.Methods(compound);
            var strategy = new RandomStrategy(7);
            var firsts = new Dictionary<string, int>();
            for (var i = 0; i < 10000; i++)
            {
                var first = strategy.OrderMethods(compound, methods, 0, new WorldState())[0].Id;
                firsts[first] = firsts.TryGetValue(first, out var count) ? count + 1 : 1;
            }

            Assert.That(firsts.Values, Has.All.InRange(3000, 3700));
        }

        /// <summary>A null generator is rejected.</summary>
        [Test]
        public void Constructor_NullRandom_ThrowsArgumentNullException()
        {
            Assert.That(() => new RandomStrategy(null), Throws.ArgumentNullException.With.Property("ParamName").EqualTo("random"));
        }

        private static string[] Order(RandomStrategy strategy, int methodCount)
        {
            var compound = TestDomains.CompoundWithMethods(methodCount);
            return strategy.OrderMethods(compound, TestDomains.Methods(compound), 0, new WorldState()).Select(m => m.Id).ToArray();
        }

        private static List<string> Orders(RandomStrategy strategy, int methodCount, int calls)
        {
            var compound = TestDomains.CompoundWithMethods(methodCount);
            var methods = TestDomains.Methods(compound);
            return Enumerable.Range(0, calls)
                .Select(_ => string.Join(",", strategy.OrderMethods(compound, methods, 0, new WorldState()).Select(m => m.Id)))
                .ToList();
        }

        private static bool IsPermutation(IReadOnlyList<Method> result, IReadOnlyList<Method> input)
        {
            return result.Count == input.Count && input.All(method => result.Count(m => ReferenceEquals(m, method)) == 1);
        }
    }
}
