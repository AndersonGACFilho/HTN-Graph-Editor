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
    using UnityEngine.Profiling;

    /// <summary>Tests of the planner's cost events and counters.</summary>
    public class PlannerEventsTests
    {
        /// <summary>PlanBuilt is raised once per call.</summary>
        [Test]
        public void Plan_WithPlan_RaisesPlanBuiltOnce()
        {
            var (planner, roots) = KeyDoor();
            var count = 0;
            planner.PlanBuilt.Subscribe(_ => count++);
            planner.Plan(roots, TestDomains.KeyDoorState());

            Assert.That(count, Is.EqualTo(1));
        }

        /// <summary>PlanDecided follows PlanBuilt.</summary>
        [Test]
        public void Plan_WithPlan_RaisesPlanDecidedAfterPlanBuilt()
        {
            var (planner, roots) = KeyDoor();
            var order = new List<string>();
            planner.PlanDecided.Subscribe(_ => order.Add("decided"));
            planner.PlanBuilt.Subscribe(_ => order.Add("built"));
            planner.Plan(roots, TestDomains.KeyDoorState());

            Assert.That(order, Is.EqualTo(new[] { "built", "decided" }));
        }

        /// <summary>PlanBuilt is raised also without a plan.</summary>
        [Test]
        public void Plan_NoPlan_StillRaisesPlanBuilt()
        {
            var (planner, roots) = KeyDoor();
            PlanningStats stats = null;
            planner.PlanBuilt.Subscribe(s => stats = s);
            planner.Plan(roots, new WorldState());

            Assert.That(stats, Is.Not.Null);
        }

        /// <summary>A failing first root gives an empty decided list.</summary>
        [Test]
        public void Plan_FirstRootFails_PlanDecidedIsEmpty()
        {
            var (planner, roots) = KeyDoor();
            IReadOnlyList<MethodDecomposition> decided = null;
            planner.PlanDecided.Subscribe(d => decided = d);
            planner.Plan(roots, new WorldState());

            Assert.That(decided, Is.Empty);
        }

        /// <summary>A failing second root keeps the first root's records.</summary>
        [Test]
        public void Plan_SecondRootFails_PlanDecidedCarriesPrefixRecords()
        {
            var r1 = Compound("r1", TestDomains.Method("r1.go", null, TestDomains.Primitive("a")));
            var r2 = Compound("r2", TestDomains.Method("r2.go", TestDomains.Is("open", true), TestDomains.Primitive("b")));
            var planner = new Planner(Domain(r1, r2), new DepthFirstStrategy());
            IReadOnlyList<MethodDecomposition> decided = null;
            planner.PlanDecided.Subscribe(d => decided = d);
            planner.Plan(new ITask[] { r1, r2 }, new WorldState());

            Assert.That(decided.Select(r => r.Method.Id), Is.EqualTo(new[] { "r1.go" }));
        }

        /// <summary>Abandoned branches never appear in the decided list.</summary>
        [Test]
        public void Plan_Backtracking_PlanDecidedOmitsAbandonedRecords()
        {
            var planner = new Planner(Domain(Gather()), new DepthFirstStrategy());
            IReadOnlyList<MethodDecomposition> decided = null;
            planner.PlanDecided.Subscribe(d => decided = d);
            planner.Plan(new ITask[] { planner.Domain.GetCompound("gather") }, new WorldState());

            Assert.That(decided.Select(r => r.Method.Id), Is.EqualTo(new[] { "gather.berries" }));
        }

        /// <summary>A throwing strategy raises no PlanBuilt.</summary>
        [Test]
        public void Plan_StrategyThrows_RaisesNoPlanBuilt()
        {
            var compound = TestDomains.CompoundWithMethods(2);
            var planner = new Planner(Domain(compound), new DropFirstStrategy());
            var count = 0;
            planner.PlanBuilt.Subscribe(_ => count++);
            try
            {
                planner.Plan(new ITask[] { compound }, new WorldState());
            }
            catch (MethodOrderingException)
            {
            }

            Assert.That(count, Is.EqualTo(0));
        }

        /// <summary>Case 9: feasible ids in declaration order.</summary>
        [Test]
        public void Plan_CaseNineDomain_FeasibleIdsInDeclarationOrder()
        {
            Assert.That(CaseNineStats().FeasibleMethodIds, Is.EqualTo(new[] { "gather.water", "gather.berries", "gather.wood", "gather.stone" }));
        }

        /// <summary>Case 9: tried ids in attempt order.</summary>
        [Test]
        public void Plan_CaseNineDomain_TriedIdsInAttemptOrder()
        {
            Assert.That(CaseNineStats().TriedMethodIds, Is.EqualTo(new[] { "gather.water", "gather.berries" }));
        }

        /// <summary>Case 9: one backtrack.</summary>
        [Test]
        public void Plan_CaseNineDomain_CountsOneBacktrack()
        {
            Assert.That(CaseNineStats().Backtracks, Is.EqualTo(1));
        }

        /// <summary>Case 1: the deepest expanded compound is at depth 1.</summary>
        [Test]
        public void Plan_KeyDoorDomain_MaxDepthIsOne()
        {
            var (planner, roots) = KeyDoor();
            PlanningStats stats = null;
            planner.PlanBuilt.Subscribe(s => stats = s);
            planner.Plan(roots, TestDomains.KeyDoorState());

            Assert.That(stats.MaxDepth, Is.EqualTo(1));
        }

        /// <summary>Feasible ids include those of an abandoned branch.</summary>
        [Test]
        public void Plan_AbandonedBranch_FeasibleIdsIncludeIt()
        {
            var bucket = TestDomains.Primitive("use_bucket", TestDomains.Is("has_bucket", true));
            var water = Compound("water", TestDomains.Method("water.fetch", null, bucket));
            var gather = Compound("gather", TestDomains.Method("gather.water", null, water), TestDomains.Method("gather.berries", null, TestDomains.Primitive("pick")));

            Assert.That(Stats(gather, new DepthFirstStrategy()).FeasibleMethodIds, Is.EqualTo(new[] { "gather.water", "gather.berries", "water.fetch" }));
        }

        /// <summary>A compound rejected by the depth limit changes no counter.</summary>
        [Test]
        public void Plan_DepthLimitReached_DoesNotCountRejectedCompound()
        {
            var domain = TestDomains.Loop();
            var planner = new Planner(domain, new DepthFirstStrategy(), new PlannerOptions(3));
            PlanningStats stats = null;
            planner.PlanBuilt.Subscribe(s => stats = s);
            planner.Plan(new ITask[] { domain.GetCompound("loop") }, new WorldState());

            Assert.That(stats.MaxDepth, Is.EqualTo(2));
        }

        /// <summary>A compound with no feasible method still counts its depth.</summary>
        [Test]
        public void Plan_CompoundWithoutFeasibleMethod_CountsItsDepth()
        {
            var blocked = Compound("blocked", TestDomains.Method("blocked.go", TestDomains.Is("open", true), TestDomains.Primitive("a")));
            var root = Compound("root", TestDomains.Method("root.go", null, blocked), TestDomains.Method("root.other", null, TestDomains.Primitive("b")));

            Assert.That(Stats(root, new DepthFirstStrategy()).MaxDepth, Is.EqualTo(1));
        }

        /// <summary>A subscriber added during a call receives the next call only.</summary>
        [Test]
        public void Plan_SubscriberAddedDuringCall_ReceivesNextCallOnly()
        {
            var (planner, roots) = KeyDoor();
            var lateCount = 0;
            var added = false;
            planner.TraceRecorded.Subscribe(_ =>
            {
                if (!added)
                {
                    added = true;
                    planner.PlanBuilt.Subscribe(__ => lateCount++);
                }
            });
            planner.Plan(roots, TestDomains.KeyDoorState());
            planner.Plan(roots, TestDomains.KeyDoorState());

            Assert.That(lateCount, Is.EqualTo(1));
        }

        /// <summary>Without subscribers, planning allocates less than with them.</summary>
        [Test]
        public void Plan_NoSubscribers_AllocatesLessThanWithSubscribers()
        {
            var (planner, roots) = KeyDoor();
            var state = TestDomains.KeyDoorState();
            var without = Allocated(planner, roots, state);
            planner.PlanBuilt.Subscribe(_ => { });
            planner.PlanDecided.Subscribe(_ => { });
            planner.TraceRecorded.Subscribe(_ => { });
            var with = Allocated(planner, roots, state);

            Assert.That(without, Is.LessThan(with));
        }

        // Counts GC.Alloc samples with the Unity profiler recorder (GC.GetAllocatedBytesForCurrentThread is 0 under Mono).
        private static int Allocated(Planner planner, ITask[] roots, WorldState state)
        {
            planner.Plan(roots, state);
            var recorder = Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            for (var i = 0; i < 1000; i++)
            {
                planner.Plan(roots, state);
            }

            recorder.enabled = false;
            recorder.CollectFromAllThreads();
            return recorder.sampleBlockCount;
        }

        private static PlanningStats CaseNineStats()
        {
            var strategy = new DeclaredHeuristicStrategy(new Dictionary<string, MethodScore>
            {
                ["gather.berries"] = MethodScores.Constant(1),
                ["gather.wood"] = MethodScores.Constant(2),
                ["gather.stone"] = MethodScores.Constant(1),
            });
            return Stats(Gather(), strategy);
        }

        private static CompoundTask Gather()
        {
            var bucket = TestDomains.Primitive("use_bucket", TestDomains.Is("has_bucket", true));
            return Compound(
                "gather",
                TestDomains.Method("gather.water", null, bucket),
                TestDomains.Method("gather.berries", null, TestDomains.Primitive("pick_berries")),
                TestDomains.Method("gather.wood", null, TestDomains.Primitive("chop")),
                TestDomains.Method("gather.stone", null, TestDomains.Primitive("mine")));
        }

        private static PlanningStats Stats(CompoundTask root, IMethodSelectionStrategy strategy)
        {
            var planner = new Planner(Domain(root), strategy);
            PlanningStats stats = null;
            planner.PlanBuilt.Subscribe(s => stats = s);
            planner.Plan(new ITask[] { root }, new WorldState());
            return stats;
        }

        private static (Planner Planner, ITask[] Roots) KeyDoor()
        {
            var domain = TestDomains.KeyDoor();
            return (new Planner(domain, new DepthFirstStrategy()), new ITask[] { domain.GetCompound("escape") });
        }

        private static CompoundTask Compound(string id, params Method[] methods)
        {
            var compound = new CompoundTask(id, id);
            foreach (var method in methods)
            {
                compound.AddMethod(method);
            }

            return compound;
        }

        private static HtnGraph.Domain.Domain Domain(params CompoundTask[] compounds)
        {
            return new HtnGraph.Domain.Domain("test", "Test", compounds);
        }
    }
}
