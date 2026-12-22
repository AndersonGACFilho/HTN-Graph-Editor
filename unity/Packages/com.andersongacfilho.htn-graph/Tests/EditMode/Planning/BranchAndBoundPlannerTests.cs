namespace HtnGraph.Tests.Planning
{
    using System.Linq;
    using HtnGraph;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;
    using static BranchAndBoundTestData;

    /// <summary>Tests of the branch-and-bound planning mode.</summary>
    public class BranchAndBoundPlannerTests
    {
        /// <summary>Without optimal search the planner returns the first-found plan.</summary>
        [Test]
        public void Plan_OptimalSearchNull_MatchesFirstFoundPlan()
        {
            var collect = Collect();
            var planner = new Planner(new HtnGraph.Domain.Domain("bnb", "Bnb", new[] { collect }), new DepthFirstStrategy());

            Assert.That(Ids(planner.Plan(new ITask[] { collect }, State())), Is.EqualTo(new[] { "walk", "walk" }));
        }

        /// <summary>The worked example returns the cheaper second method.</summary>
        [Test]
        public void Plan_CheaperSecondMethod_ReturnsCheaperPlan()
        {
            var collect = Collect();

            Assert.That(Ids(Planner(collect).Plan(new ITask[] { collect }, State())), Is.EqualTo(new[] { "dash" }));
        }

        /// <summary>The record lists the first method as failed.</summary>
        [Test]
        public void Plan_CheaperSecondMethod_RecordsFirstMethodAsFailed()
        {
            var collect = Collect();
            var record = Planner(collect).Plan(new ITask[] { collect }, State()).Decompositions.Single();

            Assert.That(
                (record.Method.Id, string.Join(",", record.Candidates.Select(m => m.Id)), string.Join(",", record.Failed.Select(m => m.Id))),
                Is.EqualTo(("collect.short", "collect.long,collect.short", "collect.long")));
        }

        /// <summary>The worked example's report: optimal, two complete plans, no prune.</summary>
        [Test]
        public void Plan_CheaperSecondMethod_ReportsProvedOptimal()
        {
            var collect = Collect();
            var report = Planner(collect).Plan(new ITask[] { collect }, State()).OptimalSearch;

            Assert.That((report.ProvedOptimal, report.CompletePlansFound, report.Prunes), Is.EqualTo((true, 2, 0)));
        }

        /// <summary>With the cheap method first, the costlier branch is cut after one walk.</summary>
        [Test]
        public void Plan_CheapFirstMethod_PrunesCostlierBranch()
        {
            var collect = Collect(longFirst: false);
            var report = Planner(collect).Plan(new ITask[] { collect }, State()).OptimalSearch;

            Assert.That((report.Prunes, report.CompletePlansFound), Is.EqualTo((1, 1)));
        }

        /// <summary>Equal costs keep the first plan found.</summary>
        [Test]
        public void Plan_EqualCosts_KeepsFirstFoundPlan()
        {
            var pick = new CompoundTask("pick", "Pick");
            pick.AddMethod(Method("pick.a", null, Step("a", 2)));
            pick.AddMethod(Method("pick.b", null, Step("b", 2)));

            Assert.That(Ids(Planner(pick).Plan(new ITask[] { pick }, State())), Is.EqualTo(new[] { "a" }));
        }

        /// <summary>A gain step disables pruning.</summary>
        [Test]
        public void Plan_GainStep_DisablesPruning()
        {
            var collect = CoinCollect();

            Assert.That(Planner(TimeAndCoins, 100, collect).Plan(new ITask[] { collect }, State(("Coins", 0))).OptimalSearch.PruningDisabled, Is.True);
        }

        /// <summary>A gain step means the plan is never claimed optimal.</summary>
        [Test]
        public void Plan_GainStep_ReportsNotProvedOptimal()
        {
            var collect = CoinCollect();

            Assert.That(Planner(TimeAndCoins, 100, collect).Plan(new ITask[] { collect }, State(("Coins", 0))).OptimalSearch.ProvedOptimal, Is.False);
        }

        /// <summary>Spending the expansion budget is reported.</summary>
        [Test]
        public void Plan_ExpansionBudgetSpent_ReportsBudgetExhausted()
        {
            var collect = Collect();

            Assert.That(Planner(TimeOnly, 1, collect).Plan(new ITask[] { collect }, State()).OptimalSearch.BudgetExhausted, Is.True);
        }

        /// <summary>The incumbent is returned when the budget runs out.</summary>
        [Test]
        public void Plan_ExpansionBudgetSpent_ReturnsIncumbent()
        {
            var collect = Collect();

            Assert.That(Ids(Planner(TimeOnly, 1, collect).Plan(new ITask[] { collect }, State())), Is.EqualTo(new[] { "walk", "walk" }));
        }

        /// <summary>Without a complete plan, the first-found prefix is returned.</summary>
        [Test]
        public void Plan_NoCompletePlan_ReturnsFirstFoundPrefix()
        {
            var collect = Collect();
            var impossible = Impossible();
            var result = Planner(collect, impossible).Plan(new ITask[] { collect, impossible }, State());

            Assert.That((Ids(result), result.UnplannedRoots.Single().Id), Is.EqualTo((new[] { "walk", "walk" }, "impossible")).Using(new ResultComparer()));
        }

        /// <summary>Without a complete plan, the report says so.</summary>
        [Test]
        public void Plan_NoCompletePlan_ReportsFoundCompletePlanFalse()
        {
            var collect = Collect();
            var impossible = Impossible();

            Assert.That(Planner(collect, impossible).Plan(new ITask[] { collect, impossible }, State()).OptimalSearch.FoundCompletePlan, Is.False);
        }

        /// <summary>The final state is the replay of the returned plan.</summary>
        [Test]
        public void Plan_ReturnedFinalState_EqualsReplayOfReturnedPlan()
        {
            var collect = Collect();

            Assert.That(Planner(collect).Plan(new ITask[] { collect }, State()).FinalState["Time"], Is.EqualTo(WorldValue.FromFloat(2)));
        }

        /// <summary>The whole root sequence is optimized, not each root greedily.</summary>
        [Test]
        public void Plan_TwoRoots_OptimizesWholeSequence()
        {
            var tired = Constraint.Named("tired", c => c.Is("tired", true));
            var rested = Constraint.Named("rested", c => c.Is("tired", false));
            var first = new CompoundTask("first", "First");
            first.AddMethod(Method("first.rush", null, Step("rush", 1, null, new Effect("tired", EffectOperator.Set, true))));
            first.AddMethod(Method("first.stroll", null, Step("stroll", 3)));
            var second = new CompoundTask("second", "Second");
            second.AddMethod(Method("second.crawl", tired, Step("crawl", 10)));
            second.AddMethod(Method("second.sprint", rested, Step("sprint", 1)));

            Assert.That(Ids(Planner(first, second).Plan(new ITask[] { first, second }, State(("tired", false)))), Is.EqualTo(new[] { "stroll", "sprint" }));
        }

        /// <summary>The planning state is never written.</summary>
        [Test]
        public void Plan_AfterSearch_PlanningStateUnchanged()
        {
            var collect = Collect();
            var state = State();
            Planner(collect).Plan(new ITask[] { collect }, state);

            Assert.That(state.ContentEquals(State()), Is.True);
        }

        /// <summary>An effect error propagates.</summary>
        [Test]
        public void Plan_EffectThrows_PropagatesAfterRollback()
        {
            var broken = new CompoundTask("broken", "Broken");
            broken.AddMethod(Method("broken.only", null, new PrimitiveTask("spend", "spend", "test.spend", null,
                new[] { new EffectSet("spend", EffectType.PlanOnly, new Effect("Fuel", EffectOperator.Subtract, 1)) })));

            Assert.Throws<MissingWorldKeyException>(() => Planner(broken).Plan(new ITask[] { broken }, State()));
        }

        private static CompoundTask CoinCollect()
        {
            var collect = new CompoundTask("collect", "Collect");
            collect.AddMethod(Method("collect.short", null, Step("dash", 2)));
            collect.AddMethod(Method("collect.coin", null, Step("grab_coin", 0, null, new Effect("Coins", EffectOperator.Add, 1))));
            return collect;
        }

        private static CompoundTask Impossible()
        {
            var impossible = new CompoundTask("impossible", "Impossible");
            impossible.AddMethod(Method("impossible.never", Constraint.Named("never", c => c.Is("never", true)), Step("never_step", 1)));
            return impossible;
        }

        private static string[] Ids(PlanningResult result)
        {
            return result.Tasks.Select(t => t.Id).ToArray();
        }

        private sealed class ResultComparer : System.Collections.IComparer
        {
            public int Compare(object x, object y)
            {
                var (xIds, xRoot) = ((string[], string))x;
                var (yIds, yRoot) = ((string[], string))y;
                return xIds.SequenceEqual(yIds) && xRoot == yRoot ? 0 : 1;
            }
        }
    }
}
