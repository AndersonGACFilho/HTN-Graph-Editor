namespace HtnGraph.Tests.Planning
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the planning trace entries.</summary>
    public class PlanningTraceTests
    {
        /// <summary>The first entry starts the root.</summary>
        [Test]
        public void Plan_KeyDoorDomain_FirstEntryIsRootStarted()
        {
            Assert.That(TraceKeyDoor().First().Kind, Is.EqualTo(PlanningTraceKind.RootStarted));
        }

        /// <summary>The key-door plan gives the full kind sequence in search order.</summary>
        [Test]
        public void Plan_KeyDoorDomain_TraceKindsInSearchOrder()
        {
            var kinds = TraceKeyDoor().Select(e => e.Kind + " " + e.Task.Id);

            Assert.That(kinds, Is.EqualTo(new[]
            {
                "RootStarted escape",
                "CompoundExpanded escape",
                "CompoundExpanded ensure_has_key",
                "PrimitivePlanned go_to_key",
                "PrimitivePlanned pickup_key",
                "MethodApplied ensure_has_key",
                "CompoundExpanded ensure_door_open",
                "PrimitivePlanned go_to_door",
                "PrimitivePlanned open_door",
                "MethodApplied ensure_door_open",
                "PrimitivePlanned go_to_goal",
                "MethodApplied escape",
            }));
        }

        /// <summary>An infeasible method lists its failed condition keys.</summary>
        [Test]
        public void Plan_InfeasibleMethod_ExpandedEntryListsFailedConditions()
        {
            var expanded = TraceKeyDoor().First(e => e.Kind == PlanningTraceKind.CompoundExpanded && e.Task.Id == "ensure_has_key");
            var infeasible = expanded.InfeasibleMethods.Single();

            Assert.That(infeasible.Method.Id + ": " + string.Join(",", infeasible.FailedConditions.Select(c => c.Condition.Key)), Is.EqualTo("ensure_has_key.already_has_key: has_key"));
        }

        /// <summary>A rejected primitive lists its failed precondition keys.</summary>
        [Test]
        public void Plan_RejectedPrimitive_EntryListsFailedPreconditions()
        {
            var entry = Trace(Blocked(), new WorldState()).Single(e => e.Kind == PlanningTraceKind.PrimitiveRejected);

            Assert.That(entry.FailedConditions.Select(c => c.Condition.Key), Is.EqualTo(new[] { "open" }));
        }

        /// <summary>A failed method raises MethodFailed.</summary>
        [Test]
        public void Plan_FailedMethod_RaisesMethodFailed()
        {
            Assert.That(Trace(Blocked(), new WorldState()).Single(e => e.Kind == PlanningTraceKind.MethodFailed).Method.Id, Is.EqualTo("door.push"));
        }

        /// <summary>An applied method carries its span.</summary>
        [Test]
        public void Plan_AppliedMethod_EntryCarriesSpan()
        {
            var applied = TraceKeyDoor().Last();

            Assert.That((applied.StartIndex, applied.EndIndex), Is.EqualTo((0, 5)));
        }

        /// <summary>The depth limit raises its own entry.</summary>
        [Test]
        public void Plan_DepthLimit_RaisesDepthLimitReached()
        {
            var domain = TestDomains.Loop();
            var planner = new Planner(domain, new DepthFirstStrategy(), new PlannerOptions(2));
            var entries = Record(planner);
            planner.Plan(new ITask[] { domain.GetCompound("loop") }, new WorldState());

            Assert.That(entries.Count(e => e.Kind == PlanningTraceKind.DepthLimitReached), Is.EqualTo(1));
        }

        /// <summary>Only the first failing root is reported as unplanned.</summary>
        [Test]
        public void Plan_RootFails_RaisesRootUnplannedOnce()
        {
            var door = Blocked();
            var domain = new HtnGraph.Domain.Domain("test", "Test", new[] { door });
            var planner = new Planner(domain, new DepthFirstStrategy());
            var entries = Record(planner);
            planner.Plan(new ITask[] { door, door }, new WorldState());

            Assert.That(entries.Count(e => e.Kind == PlanningTraceKind.RootUnplanned), Is.EqualTo(1));
        }

        private static List<PlanningTraceEntry> TraceKeyDoor()
        {
            var domain = TestDomains.KeyDoor();
            var planner = new Planner(domain, new DepthFirstStrategy());
            var entries = Record(planner);
            planner.Plan(new ITask[] { domain.GetCompound("escape") }, TestDomains.KeyDoorState());
            return entries;
        }

        private static List<PlanningTraceEntry> Trace(CompoundTask root, WorldState state)
        {
            var planner = new Planner(new HtnGraph.Domain.Domain("test", "Test", new[] { root }), new DepthFirstStrategy());
            var entries = Record(planner);
            planner.Plan(new ITask[] { root }, state);
            return entries;
        }

        private static List<PlanningTraceEntry> Record(Planner planner)
        {
            var entries = new List<PlanningTraceEntry>();
            planner.TraceRecorded.Subscribe(entries.Add);
            return entries;
        }

        private static CompoundTask Blocked()
        {
            var door = new CompoundTask("door", "Door");
            door.AddMethod(TestDomains.Method("door.push", null, TestDomains.Primitive("push", TestDomains.Is("open", true))));
            return door;
        }
    }
}
