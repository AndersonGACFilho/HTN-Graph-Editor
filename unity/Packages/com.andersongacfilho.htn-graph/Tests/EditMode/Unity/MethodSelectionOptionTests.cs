namespace HtnGraph.Tests.Unity
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.Tests.Execution;
    using HtnGraph.Unity;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the inspector strategy options.</summary>
    public class MethodSelectionOptionTests
    {
        /// <summary>Depth First builds a DepthFirstStrategy.</summary>
        [Test]
        public void DepthFirstOption_CreateStrategy_ReturnsDepthFirstStrategy()
        {
            Assert.That(new DepthFirstOption().CreateStrategy(1), Is.InstanceOf<DepthFirstStrategy>());
        }

        /// <summary>With the agent seed, orders match a RandomStrategy of that seed.</summary>
        [Test]
        public void RandomOption_UseAgentSeed_UsesAgentSeed()
        {
            Assert.That(Orders(new RandomOption().CreateStrategy(42)), Is.EqualTo(Orders(new RandomStrategy(42))));
        }

        /// <summary>With a fixed seed, the agent seed is ignored.</summary>
        [Test]
        public void RandomOption_FixedSeed_IgnoresAgentSeed()
        {
            var option = TestFields.Set(TestFields.Set(new RandomOption(), "_useAgentSeed", false), "_fixedSeed", 7);

            Assert.That(Orders(option.CreateStrategy(42)), Is.EqualTo(Orders(new RandomStrategy(7))));
        }

        /// <summary>Constant scores put the lowest score first.</summary>
        [Test]
        public void DeclaredHeuristicOption_Scores_OrderMethods()
        {
            var option = TestFields.Set(new DeclaredHeuristicOption(), "_scores", new List<MethodScoreEntry>
            {
                new MethodScoreEntry { MethodId = "pick.a", Score = 5 },
                new MethodScoreEntry { MethodId = "pick.b", Score = 1 },
                new MethodScoreEntry { MethodId = "pick.c", Score = 3 },
            });

            Assert.That(Orders(option.CreateStrategy(1)).First(), Is.EqualTo("pick.b,pick.c,pick.a"));
        }

        /// <summary>Each call returns a new copy of the serialized strategy.</summary>
        [Test]
        public void SerializedStrategyOption_CreateStrategy_ReturnsCopy()
        {
            var original = new SerializableTestStrategy { Bias = 9 };
            var option = new SerializedStrategyOption(original);
            var copy = (SerializableTestStrategy)option.CreateStrategy(1);

            Assert.That((ReferenceEquals(copy, original), copy.Bias), Is.EqualTo((false, 9)));
        }

        private static List<string> Orders(IMethodSelectionStrategy strategy)
        {
            var pick = new CompoundTask("pick", "Pick");
            foreach (var id in new[] { "a", "b", "c" })
            {
                pick.AddMethod(AgentTestKit.Method("pick." + id, null, null, AgentTestKit.Primitive(id)));
            }

            return Enumerable.Range(0, 5)
                .Select(_ => string.Join(",", strategy.OrderMethods(pick, pick.Methods, 0, new WorldState()).Select(m => m.Id)))
                .ToList();
        }
    }
}
