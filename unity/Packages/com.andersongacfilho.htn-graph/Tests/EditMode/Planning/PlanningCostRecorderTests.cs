namespace HtnGraph.Tests.Planning
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the planning cost recorder and its summary line.</summary>
    public class PlanningCostRecorderTests
    {
        private static readonly CompoundTask Task = new CompoundTask("pick", "Pick");
        private static readonly Method First = new Method("pick.first", "First", new Constraint[0], new ITask[0]);
        private static readonly Method Second = new Method("pick.second", "Second", new Constraint[0], new ITask[0]);

        /// <summary>No plans give zeros.</summary>
        [Test]
        public void Snapshot_NoPlans_ReturnsZeros()
        {
            var cost = new PlanningCostRecorder().Snapshot();

            Assert.That((cost.PlansBuilt, cost.Replans, cost.FeasibleMethods, cost.TriedMethods, cost.Backtracks, cost.MaxDepth, cost.Decisions), Is.EqualTo((0, 0, 0, 0, 0, 0, 0)));
        }

        /// <summary>Three plans give two replans.</summary>
        [Test]
        public void Snapshot_ThreePlans_ReplansIsTwo()
        {
            var recorder = new PlanningCostRecorder();
            for (var i = 0; i < 3; i++)
            {
                recorder.OnPlanBuilt(Stats(1, 1, 0, 0));
            }

            Assert.That(recorder.Snapshot().Replans, Is.EqualTo(2));
        }

        /// <summary>Feasible and tried counts are summed.</summary>
        [Test]
        public void Snapshot_TwoStats_SumsFeasibleAndTried()
        {
            var recorder = new PlanningCostRecorder();
            recorder.OnPlanBuilt(Stats(3, 1, 0, 0));
            recorder.OnPlanBuilt(Stats(2, 2, 1, 0));
            var cost = recorder.Snapshot();

            Assert.That((cost.FeasibleMethods, cost.TriedMethods), Is.EqualTo((5, 3)));
        }

        /// <summary>The depth is the maximum.</summary>
        [Test]
        public void Snapshot_TwoStats_TakesMaximumDepth()
        {
            var recorder = new PlanningCostRecorder();
            recorder.OnPlanBuilt(Stats(1, 1, 0, 3));
            recorder.OnPlanBuilt(Stats(1, 1, 0, 1));

            Assert.That(recorder.Snapshot().MaxDepth, Is.EqualTo(3));
        }

        /// <summary>A single candidate is not a decision.</summary>
        [Test]
        public void OnPlanDecided_SingleCandidate_IsNotADecision()
        {
            var recorder = new PlanningCostRecorder();
            recorder.OnPlanDecided(new[] { new MethodDecomposition(First, Task, 0, 0, 0, new[] { First }, new Method[0]) });

            Assert.That(recorder.Snapshot().Decisions, Is.EqualTo(0));
        }

        /// <summary>Two candidates are a decision.</summary>
        [Test]
        public void OnPlanDecided_TwoCandidates_IsADecision()
        {
            var recorder = new PlanningCostRecorder();
            recorder.OnPlanDecided(new[] { new MethodDecomposition(First, Task, 0, 0, 0, new[] { First, Second }, new Method[0]) });

            Assert.That(recorder.Snapshot().Decisions, Is.EqualTo(1));
        }

        /// <summary>Disposing the attachment stops recording.</summary>
        [Test]
        public void Attach_DisposeHandle_StopsRecording()
        {
            var (planner, roots) = KeyDoor();
            var recorder = new PlanningCostRecorder();
            recorder.Attach(planner).Dispose();
            planner.Plan(roots, TestDomains.KeyDoorState());

            Assert.That(recorder.Snapshot().PlansBuilt, Is.EqualTo(0));
        }

        /// <summary>A recorder attached to two planners sums both.</summary>
        [Test]
        public void Attach_TwoPlanners_SumsBoth()
        {
            var (first, roots) = KeyDoor();
            var (second, _) = KeyDoor();
            var recorder = new PlanningCostRecorder();
            recorder.Attach(first);
            recorder.Attach(second);
            first.Plan(roots, TestDomains.KeyDoorState());
            second.Plan(new ITask[] { second.Domain.GetCompound("escape") }, TestDomains.KeyDoorState());

            Assert.That(recorder.Snapshot().PlansBuilt, Is.EqualTo(2));
        }

        /// <summary>Reset forgets everything.</summary>
        [Test]
        public void Reset_AfterPlans_ReturnsZeros()
        {
            var recorder = new PlanningCostRecorder();
            recorder.OnPlanBuilt(Stats(1, 1, 0, 0));
            recorder.Reset();

            Assert.That(recorder.Snapshot().PlansBuilt, Is.EqualTo(0));
        }

        /// <summary>Counts of one use singular nouns.</summary>
        [Test]
        public void ToString_OnePlan_UsesSingularNouns()
        {
            var cost = new PlanningCost(1, TimeSpan.FromTicks(500), 1, 1, 1, 0, 1);

            Assert.That(cost.ToString(), Is.EqualTo("Planning: 1 plan (0 replans), 1 of 1 feasible method tried, 1 backtrack, depth 0, 1 decision, 0.05 ms"));
        }

        /// <summary>Other counts use plural nouns.</summary>
        [Test]
        public void ToString_ThreePlans_UsesPluralNouns()
        {
            var cost = new PlanningCost(3, TimeSpan.FromTicks(1200), 7, 4, 0, 1, 2);

            Assert.That(cost.ToString(), Is.EqualTo("Planning: 3 plans (2 replans), 4 of 7 feasible methods tried, 0 backtracks, depth 1, 2 decisions, 0.12 ms"));
        }

        private static PlanningStats Stats(int feasible, int tried, int backtracks, int depth)
        {
            return new PlanningStats(TimeSpan.Zero, new string[feasible], new string[tried], backtracks, depth);
        }

        private static (Planner Planner, ITask[] Roots) KeyDoor()
        {
            var domain = TestDomains.KeyDoor();
            return (new Planner(domain, new DepthFirstStrategy()), new ITask[] { domain.GetCompound("escape") });
        }
    }
}
