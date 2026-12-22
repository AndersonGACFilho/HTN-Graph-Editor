namespace HtnGraph.Tests.Planning
{
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using NUnit.Framework;
    using static BranchAndBoundTestData;

    /// <summary>Tests of the planning events in branch-and-bound mode.</summary>
    public class BranchAndBoundEventsTests
    {
        /// <summary>PlanBuilt is raised once per call.</summary>
        [Test]
        public void Plan_OneCall_RaisesPlanBuiltOnce()
        {
            var collect = Collect();
            var planner = Planner(collect);
            var count = 0;
            planner.PlanBuilt.Subscribe(_ => count++);
            planner.Plan(new ITask[] { collect }, State());

            Assert.That(count, Is.EqualTo(1));
        }

        /// <summary>PlanDecided is raised once per call.</summary>
        [Test]
        public void Plan_OneCall_RaisesPlanDecidedOnce()
        {
            var collect = Collect();
            var planner = Planner(collect);
            var count = 0;
            planner.PlanDecided.Subscribe(_ => count++);
            planner.Plan(new ITask[] { collect }, State());

            Assert.That(count, Is.EqualTo(1));
        }

        /// <summary>A pruned attempt counts as a backtrack.</summary>
        [Test]
        public void Plan_PrunedAttempt_CountedAsBacktrack()
        {
            var collect = Collect(longFirst: false);
            var planner = Planner(collect);
            PlanningStats stats = null;
            planner.PlanBuilt.Subscribe(s => stats = s);
            planner.Plan(new ITask[] { collect }, State());

            Assert.That(stats.Backtracks, Is.EqualTo(1));
        }
    }
}
