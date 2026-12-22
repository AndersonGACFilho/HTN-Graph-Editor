namespace HtnGraph.Tests.Planning
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Cost;
    using HtnGraph.Diagnostics;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using NUnit.Framework;
    using static CostTestDomains;

    /// <summary>Tests of the cost-ordered strategy.</summary>
    public class CostOrderedStrategyTests
    {
        /// <summary>Cautious weights offer the safe route first (1.6 against 2.8).</summary>
        [Test]
        public void OrderMethods_CautiousWeights_OffersSafeRouteFirst()
        {
            Assert.That(Ids(new CostOrderedStrategy(Model(Cautious)), ReachGoal()), Is.EqualTo(new[] { "reach_goal.safe_route", "reach_goal.short_route" }));
        }

        /// <summary>Aggressive weights offer the short route first (2.2 against 3.4).</summary>
        [Test]
        public void OrderMethods_AggressiveWeights_OffersShortRouteFirst()
        {
            Assert.That(Ids(new CostOrderedStrategy(Model(Aggressive)), ReachGoal()), Is.EqualTo(new[] { "reach_goal.short_route", "reach_goal.safe_route" }));
        }

        /// <summary>Equal costs keep port order.</summary>
        [Test]
        public void OrderMethods_EqualCosts_KeepsPortOrder()
        {
            var pick = new CompoundTask("pick", "Pick");
            pick.AddMethod(Method("pick.b", null, Step("b", 1, 1)));
            pick.AddMethod(Method("pick.a", null, Step("a", 1, 1)));

            Assert.That(Ids(new CostOrderedStrategy(Model(Cautious)), pick), Is.EqualTo(new[] { "pick.b", "pick.a" }));
        }

        /// <summary>An infeasible estimate goes last and stays offered.</summary>
        [Test]
        public void OrderMethods_InfeasibleEstimate_OffersMethodLast()
        {
            var pick = new CompoundTask("pick", "Pick");
            pick.AddMethod(Method("pick.blocked", null, Step("blocked", 0, 0, Never())));
            pick.AddMethod(Method("pick.costly", null, Step("costly", 9, 9)));

            Assert.That(Ids(new CostOrderedStrategy(Model(Cautious)), pick), Is.EqualTo(new[] { "pick.costly", "pick.blocked" }));
        }

        /// <summary>The result is always a permutation of the input.</summary>
        [Test]
        public void OrderMethods_Always_ReturnsPermutationOfInput()
        {
            var goal = ReachGoal();

            Assert.That(Ids(new CostOrderedStrategy(Model(Aggressive)), goal), Is.EquivalentTo(goal.Methods.Select(m => m.Id)));
        }

        /// <summary>A preference change between calls reorders the methods without rebuilding the strategy.</summary>
        [Test]
        public void OrderMethods_PreferenceChangedBetweenCalls_ReordersMethods()
        {
            var preference = new MutablePreference { Weights = Cautious };
            var strategy = new CostOrderedStrategy(Model(preference));
            var goal = ReachGoal();
            var first = Ids(strategy, goal);
            preference.Weights = Aggressive;

            Assert.That(Ids(strategy, goal), Is.EqualTo(first.Reverse()));
        }

        /// <summary>The received state is not written.</summary>
        [Test]
        public void OrderMethods_AfterCall_ReceivedStateUnchanged()
        {
            var goal = ReachGoal();
            var state = Start();
            new CostOrderedStrategy(Model(Cautious)).OrderMethods(goal, goal.Methods, 0, state);

            Assert.That(state.ContentEquals(Start()), Is.True);
        }

        /// <summary>A logger receives one debug line per call.</summary>
        [Test]
        public void OrderMethods_LoggerGiven_LogsOneDebugLine()
        {
            var logger = new LinesLogger();
            var goal = ReachGoal();
            new CostOrderedStrategy(Model(Cautious), logger: logger).OrderMethods(goal, goal.Methods, 0, Start());

            Assert.That(logger.Lines, Is.EqualTo(new[]
            {
                "Task reach_goal: cost estimates [reach_goal.safe_route=Complete:(4, 1), reach_goal.short_route=Complete:(2, 3)]",
            }));
        }

        private static string[] Ids(CostOrderedStrategy strategy, CompoundTask task)
        {
            return strategy.OrderMethods(task, task.Methods, 0, Start()).Select(m => m.Id).ToArray();
        }

        private sealed class MutablePreference : ICurrentPreference
        {
            public PreferenceWeights Weights { get; set; }
        }

        private sealed class LinesLogger : IHtnLogger
        {
            public List<string> Lines { get; } = new List<string>();

            public bool IsEnabled(HtnLogLevel level)
            {
                return true;
            }

            public void Log(HtnLogLevel level, string message)
            {
                Lines.Add(message);
            }
        }
    }
}
