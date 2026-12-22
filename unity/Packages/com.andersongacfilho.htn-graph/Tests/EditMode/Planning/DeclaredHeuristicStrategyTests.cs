namespace HtnGraph.Tests.Planning
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the declared heuristic strategy.</summary>
    public class DeclaredHeuristicStrategyTests
    {
        /// <summary>A lower score comes first.</summary>
        [Test]
        public void OrderMethods_LowerScore_ComesFirst()
        {
            Assert.That(Order(Scores(("pick.m0", 2.0), ("pick.m1", 1.0)), 2), Is.EqualTo(new[] { "pick.m1", "pick.m0" }));
        }

        /// <summary>Equal scores keep declaration order.</summary>
        [Test]
        public void OrderMethods_EqualScores_KeepDeclarationOrder()
        {
            Assert.That(Order(Scores(("pick.m0", 1.0), ("pick.m1", 1.0)), 2), Is.EqualTo(new[] { "pick.m0", "pick.m1" }));
        }

        /// <summary>An undeclared method scores 0.</summary>
        [Test]
        public void OrderMethods_UndeclaredMethod_ScoresZero()
        {
            Assert.That(Order(Scores(("pick.m0", 1.0)), 2), Is.EqualTo(new[] { "pick.m1", "pick.m0" }));
        }

        /// <summary>An undeclared method ties with an explicit 0.</summary>
        [Test]
        public void OrderMethods_UndeclaredAndZeroScore_KeepDeclarationOrder()
        {
            Assert.That(Order(Scores(("pick.m1", 0.0)), 2), Is.EqualTo(new[] { "pick.m0", "pick.m1" }));
        }

        /// <summary>Conformance case 9: water (0), berries (1), stone (1), wood (2).</summary>
        [Test]
        public void OrderMethods_CaseNineExample_ReturnsWaterBerriesStoneWood()
        {
            var gather = new CompoundTask("gather", "Gather");
            foreach (var name in new[] { "water", "berries", "wood", "stone" })
            {
                gather.AddMethod(new Method("gather." + name, name, new Constraint[0], new ITask[0]));
            }

            var strategy = new DeclaredHeuristicStrategy(new Dictionary<string, MethodScore>
            {
                ["gather.berries"] = MethodScores.Constant(1),
                ["gather.wood"] = MethodScores.FromKey("forest_distance"),
                ["gather.stone"] = MethodScores.Constant(1),
            });
            var order = strategy.OrderMethods(gather, gather.Methods, 0, TestDomains.State(("forest_distance", 2))).Select(m => m.Id);

            Assert.That(order, Is.EqualTo(new[] { "gather.water", "gather.berries", "gather.stone", "gather.wood" }));
        }

        /// <summary>A state-dependent score reads the simulated state.</summary>
        [Test]
        public void OrderMethods_StateDependentScore_ReadsSimulatedState()
        {
            var strategy = new DeclaredHeuristicStrategy(new Dictionary<string, MethodScore>
            {
                ["pick.m0"] = MethodScores.FromKey("cost"),
                ["pick.m1"] = MethodScores.Constant(5),
            });

            Assert.That(Order(strategy, 2, TestDomains.State(("cost", 9))), Is.EqualTo(new[] { "pick.m1", "pick.m0" }));
        }

        /// <summary>-Infinity comes first.</summary>
        [Test]
        public void OrderMethods_NegativeInfinity_ComesFirst()
        {
            Assert.That(Order(Scores(("pick.m0", double.PositiveInfinity), ("pick.m1", double.NegativeInfinity)), 3), Is.EqualTo(new[] { "pick.m1", "pick.m2", "pick.m0" }));
        }

        /// <summary>Each score is evaluated once per call.</summary>
        [Test]
        public void OrderMethods_EachScore_EvaluatedOnce()
        {
            var calls = 0;
            var strategy = new DeclaredHeuristicStrategy(new Dictionary<string, MethodScore>
            {
                ["pick.m0"] = _ => { calls++; return 1; },
                ["pick.m1"] = _ => { calls++; return 0; },
            });
            Order(strategy, 2, new WorldState());

            Assert.That(calls, Is.EqualTo(2));
        }

        /// <summary>Scores are evaluated in declaration order.</summary>
        [Test]
        public void OrderMethods_Scores_EvaluatedInDeclarationOrder()
        {
            var seen = new List<string>();
            var strategy = new DeclaredHeuristicStrategy(new Dictionary<string, MethodScore>
            {
                ["pick.m1"] = _ => { seen.Add("m1"); return 0; },
                ["pick.m0"] = _ => { seen.Add("m0"); return 1; },
            });
            Order(strategy, 2, new WorldState());

            Assert.That(seen, Is.EqualTo(new[] { "m0", "m1" }));
        }

        /// <summary>A NaN score is rejected.</summary>
        [Test]
        public void OrderMethods_NaNScore_ThrowsInvalidOperationException()
        {
            Assert.That(
                () => Order(Scores(("pick.m0", double.NaN)), 1),
                Throws.InvalidOperationException.With.Message.EqualTo("Score of method 'pick.m0' is NaN."));
        }

        /// <summary>No methods give an empty result.</summary>
        [Test]
        public void OrderMethods_EmptyList_ReturnsEmpty()
        {
            Assert.That(Order(Scores(), 0), Is.Empty);
        }

        /// <summary>Changing the caller's dictionary after construction changes nothing.</summary>
        [Test]
        public void Constructor_CallerMutatesDictionary_OrderUnchanged()
        {
            var scores = new Dictionary<string, MethodScore> { ["pick.m0"] = MethodScores.Constant(2) };
            var strategy = new DeclaredHeuristicStrategy(scores);
            scores["pick.m0"] = MethodScores.Constant(-1);

            Assert.That(Order(strategy, 2, new WorldState()), Is.EqualTo(new[] { "pick.m1", "pick.m0" }));
        }

        /// <summary>A null score delegate is rejected.</summary>
        [Test]
        public void Constructor_NullScoreValue_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new DeclaredHeuristicStrategy(new Dictionary<string, MethodScore> { ["pick.m0"] = null }));
        }

        /// <summary>An id that names no method of the domain is reported.</summary>
        [Test]
        public void FindUnknownMethodIds_IdNotInDomain_ReturnsIt()
        {
            Assert.That(Scores(("pick.m0", 1.0), ("pick.zz", 1.0)).FindUnknownMethodIds(Domain(2)), Is.EqualTo(new[] { "pick.zz" }));
        }

        /// <summary>Known ids are not reported.</summary>
        [Test]
        public void FindUnknownMethodIds_AllIdsKnown_ReturnsEmpty()
        {
            Assert.That(Scores(("pick.m0", 1.0), ("pick.m1", 1.0)).FindUnknownMethodIds(Domain(2)), Is.Empty);
        }

        private static DeclaredHeuristicStrategy Scores(params (string Id, double Score)[] scores)
        {
            return new DeclaredHeuristicStrategy(scores.ToDictionary(s => s.Id, s => MethodScores.Constant(s.Score)));
        }

        private static string[] Order(DeclaredHeuristicStrategy strategy, int methodCount, IReadOnlyWorldState state = null)
        {
            var compound = TestDomains.CompoundWithMethods(methodCount);
            return strategy.OrderMethods(compound, TestDomains.Methods(compound), 0, state ?? new WorldState()).Select(m => m.Id).ToArray();
        }

        private static HtnGraph.Domain.Domain Domain(int methodCount)
        {
            return new HtnGraph.Domain.Domain("test", "Test", new[] { TestDomains.CompoundWithMethods(methodCount) });
        }
    }
}
