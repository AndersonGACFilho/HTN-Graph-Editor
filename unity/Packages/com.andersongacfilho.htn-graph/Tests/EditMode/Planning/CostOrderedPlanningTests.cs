namespace HtnGraph.Tests.Planning
{
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using NUnit.Framework;
    using static CostTestDomains;

    /// <summary>The planner with the cost-ordered strategy still backtracks.</summary>
    public class CostOrderedPlanningTests
    {
        /// <summary>The method estimated cheapest fails beyond the lookahead; the planner backtracks to the next.</summary>
        [Test]
        public void Planner_CheapestMethodFailsDuringPlanning_BacktracksToNext()
        {
            var dead = new CompoundTask("dead_end", "Dead end");
            dead.AddMethod(Method("dead_end.never", Never(), Step("unreachable", 0, 0)));
            var travel = new CompoundTask("travel", "Travel");
            travel.AddMethod(Method("travel.cheap", null, Step("cheap_start", 0, 0), dead));
            travel.AddMethod(Method("travel.costly", null, Step("costly", 5, 5)));
            var planner = new Planner(
                new HtnGraph.Domain.Domain("travel", "Travel", new[] { travel, dead }),
                new CostOrderedStrategy(Model(Cautious), new CostLookaheadOptions(maxDepth: 0)));

            Assert.That(planner.Plan(new ITask[] { travel }, Start()).Tasks.Select(t => t.Id), Is.EqualTo(new[] { "costly" }));
        }
    }
}
