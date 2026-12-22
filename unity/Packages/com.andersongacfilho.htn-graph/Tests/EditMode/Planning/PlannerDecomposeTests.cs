namespace HtnGraph.Tests.Planning
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Planning;
    using HtnGraph.Tests.Execution;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of decomposing one compound with excluded top-level methods.</summary>
    public class PlannerDecomposeTests
    {
        /// <summary>An excluded method never reaches the strategy.</summary>
        [Test]
        public void Decompose_ExcludedMethod_NotOfferedToStrategy()
        {
            var deliver = ReplanDomains.Deliver();
            var getPackage = (CompoundTask)deliver.Methods[0].Subtasks[0];
            var strategy = new OfferedStrategy();
            new Planner(new HtnGraph.Domain.Domain("d", "D", new[] { deliver }), strategy)
                .Decompose(getPackage, ReplanDomains.DeliverState(), new[] { "get_package.from_shelf" });

            Assert.That(strategy.Offered[0], Is.EqualTo(new[] { "get_package.from_truck" }));
        }

        /// <summary>The exclusion applies to the top compound only, not to nested occurrences.</summary>
        [Test]
        public void Decompose_ExcludedMethodNested_StillAvailableBelowTop()
        {
            var wrapped = AgentTestKit.Is("wrapped", true);
            var pick = new CompoundTask("pick", "Pick");
            pick.AddMethod(AgentTestKit.Method("pick.wrap", AgentTestKit.Is("wrapped", false), null,
                AgentTestKit.Primitive("mark", effects: AgentTestKit.Set("wrapped", true, EffectType.PlanOnly)), pick));
            pick.AddMethod(AgentTestKit.Method("pick.leaf", wrapped, null, AgentTestKit.Primitive("leaf")));
            var state = new WorldState();
            state.Set("wrapped", false);
            var result = new Planner(new HtnGraph.Domain.Domain("d", "D", new[] { pick }), new DepthFirstStrategy())
                .Decompose(pick, state, new[] { "pick.leaf" });

            Assert.That(result.Tasks.Select(t => t.Id), Is.EqualTo(new[] { "mark", "leaf" }));
        }

        /// <summary>Excluding the only feasible method leaves the compound unplanned.</summary>
        [Test]
        public void Decompose_NoFeasibleMethodLeft_ReturnsNoPlan()
        {
            var pass = (CompoundTask)ReplanDomains.Door().Methods[0].Subtasks[1];
            var result = ReplanDomains.Planner(ReplanDomains.Door()).Decompose(pass, ReplanDomains.DoorState(), new[] { "pass.push" });

            Assert.That((result.HasPlan, result.UnplannedRoots.Count), Is.EqualTo((false, 1)));
        }

        /// <summary>Each call raises PlanBuilt once and PlanDecided never.</summary>
        [Test]
        public void Decompose_Call_RaisesPlanBuiltOnce()
        {
            var door = ReplanDomains.Door();
            var planner = ReplanDomains.Planner(door);
            var built = 0;
            var decided = 0;
            planner.PlanBuilt.Subscribe(_ => built++);
            planner.PlanDecided.Subscribe(_ => decided++);
            planner.Decompose(door, ReplanDomains.DoorState(), null);

            Assert.That((built, decided), Is.EqualTo((1, 0)));
        }

        private sealed class OfferedStrategy : IMethodSelectionStrategy
        {
            public List<string[]> Offered { get; } = new List<string[]>();

            public IReadOnlyList<Method> OrderMethods(CompoundTask task, IReadOnlyList<Method> feasibleMethods, int depth, IReadOnlyWorldState state)
            {
                Offered.Add(feasibleMethods.Select(m => m.Id).ToArray());
                return feasibleMethods;
            }
        }
    }
}
