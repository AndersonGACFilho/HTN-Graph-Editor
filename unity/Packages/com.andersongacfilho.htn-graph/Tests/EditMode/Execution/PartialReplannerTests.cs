namespace HtnGraph.Tests.Execution
{
    using System.Linq;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;
    using static ReplanDomains;

    /// <summary>Tests of the partial replanner: targets, boundary, splice, revalidation and climbing.</summary>
    public class PartialReplannerTests
    {
        /// <summary>Rule 12: the shelf route becomes the truck route.</summary>
        [Test]
        public void TryReplan_InfeasibleTaskInInnerMethod_RedecomposesInnerCompound()
        {
            Assert.That(Ids(ShelfBlocked(withDrone: false).Plan), Is.EqualTo(new[] { "go_truck", "pick", "carry", "drop" }));
        }

        /// <summary>The failed method is the one excluded.</summary>
        [Test]
        public void TryReplan_InfeasibleTaskInInnerMethod_ExcludesFailedMethod()
        {
            Assert.That(ShelfBlocked(withDrone: false).Record.ExcludedMethodIds, Is.EqualTo(new[] { "get_package.from_shelf" }));
        }

        /// <summary>When the inner attempt fails, the parent is redecomposed.</summary>
        [Test]
        public void TryReplan_InnerAttemptFails_ClimbsToParent()
        {
            var outcome = ShelfBlocked(withDrone: true, truckAway: true);

            Assert.That((outcome.Record.TargetCompoundId, outcome.Record.LevelsClimbed, Ids(outcome.Plan)), Is.EqualTo(("deliver", 1, new[] { "fly" })).Using(new OutcomeComparer()));
        }

        /// <summary>Rule 13: when the root attempt fails, the chain fails.</summary>
        [Test]
        public void TryReplan_RootAttemptFails_ReturnsNotSucceeded()
        {
            Assert.That(ShelfBlocked(withDrone: false, truckAway: true).Succeeded, Is.False);
        }

        /// <summary>Rule 14: the slice after the cursor is redecomposed from the boundary state.</summary>
        [Test]
        public void TryReplan_SliceAfterCursor_UsesBoundaryState()
        {
            Assert.That(Ids(EnterJammed(cursor: 0, started: false).Plan), Is.EqualTo(new[] { "unlock", "kick", "shove", "heave", "exit" }));
        }

        /// <summary>An opened method splices from the cursor.</summary>
        [Test]
        public void TryReplan_OpenedMethod_SplicesFromCursor()
        {
            Assert.That(EnterJammed(cursor: 2, started: false).Record.SpliceStart, Is.EqualTo(2));
        }

        /// <summary>Splicing at a started cursor replaces the running action.</summary>
        [Test]
        public void TryReplan_OpenedMethodWithRunningTask_ReportsReplacesRunningAction()
        {
            Assert.That(EnterJammed(cursor: 2, started: true).ReplacesRunningAction, Is.True);
        }

        /// <summary>A slice after the cursor leaves the running action alone.</summary>
        [Test]
        public void TryReplan_SliceAfterCursor_DoesNotReplaceRunningAction()
        {
            Assert.That(EnterJammed(cursor: 0, started: true).ReplacesRunningAction, Is.False);
        }

        /// <summary>A longer sub-plan extends its ancestor.</summary>
        [Test]
        public void TryReplan_LongerSubPlan_ExtendsAncestorEnd()
        {
            Assert.That(Record(EnterJammed(0, false).Plan, "door.through").EndIndex, Is.EqualTo(5));
        }

        /// <summary>A longer sub-plan shifts the records after its slice.</summary>
        [Test]
        public void TryReplan_LongerSubPlan_ShiftsLaterRecords()
        {
            var leave = Record(EnterJammed(0, false).Plan, "leave.go");

            Assert.That((leave.StartIndex, leave.EndIndex), Is.EqualTo((4, 5)));
        }

        /// <summary>Inserted records are offset by the boundary and the target's depth.</summary>
        [Test]
        public void TryReplan_SubPlanRecords_OffsetByBoundaryAndDepth()
        {
            var kick = Record(EnterJammed(0, false).Plan, "pass.kick");

            Assert.That((kick.StartIndex, kick.EndIndex, kick.Depth), Is.EqualTo((1, 4, 1)));
        }

        /// <summary>A spliced plan that fails validation climbs one level.</summary>
        [Test]
        public void TryReplan_RevalidationFindsViolation_ClimbsOneLevel()
        {
            var outcome = ShelfBlocked(withDrone: true, carryNeedsShelf: true);

            Assert.That((outcome.Record.TargetCompoundId, outcome.Record.LevelsClimbed), Is.EqualTo(("deliver", 1)));
        }

        /// <summary>An unjustified method is the first target.</summary>
        [Test]
        public void TryReplan_UnjustifiedMethod_TargetsViolatedMethodRecord()
        {
            var root = Deliver(shelfInvariant: true);
            var planner = Planner(root);
            var plan = PlanFor(planner, root, DeliverState()).Advance();
            var state = DeliverState();
            state.Set("shelf_lit", false);
            var violation = new PlanValidator().Validate(plan, state).Violation;
            var outcome = new PartialReplanner(planner, new PlanValidator()).TryReplan(
                plan, new PartialReplanRequest(ReplanTrigger.UnjustifiedMethod, plan.ExecutedCount + violation.PlanIndex, violation), state);

            Assert.That((outcome.Record.TargetCompoundId, Ids(outcome.Plan)), Is.EqualTo(("get_package", new[] { "go_shelf", "go_truck", "pick", "carry", "drop" })).Using(new OutcomeComparer()));
        }

        /// <summary>An empty method at the boundary that is not a descendant is kept.</summary>
        [Test]
        public void TryReplan_EmptyMethodAtBoundary_KeptWhenNotDescendant()
        {
            var root = Door();
            var planner = Planner(root);
            var plan = PlanFor(planner, root, DoorState(unlocked: true));
            var state = DoorState(unlocked: true);
            state.Set("jammed", true);
            var outcome = Replan(planner, plan, state);
            var already = Record(outcome.Plan, "prepare.already");

            Assert.That((already.StartIndex, already.EndIndex), Is.EqualTo((0, 0)));
        }

        /// <summary>The discarded tasks are the removed slice.</summary>
        [Test]
        public void TryReplan_Success_DiscardedTasksListRemovedTasks()
        {
            Assert.That(ShelfBlocked(withDrone: false).Record.DiscardedTasks.Select(t => t.Id), Is.EqualTo(new[] { "go_shelf", "pick" }));
        }

        private static PartialReplanOutcome ShelfBlocked(bool withDrone, bool truckAway = false, bool carryNeedsShelf = false)
        {
            var root = Deliver(withDrone, carryNeedsShelf);
            var planner = Planner(root);
            var plan = PlanFor(planner, root, DeliverState()).StartCurrent();
            var state = DeliverState(truckAway);
            state.Set("shelf_blocked", true);
            return Replan(planner, plan, state);
        }

        private static PartialReplanOutcome EnterJammed(int cursor, bool started)
        {
            var root = Door();
            var planner = Planner(root);
            var plan = PlanFor(planner, root, DoorState());
            for (var i = 0; i < cursor; i++)
            {
                plan = plan.Advance();
            }

            if (started)
            {
                plan = plan.StartCurrent();
            }

            var state = DoorState(unlocked: cursor > 0);
            state.Set("jammed", true);
            return Replan(planner, plan, state);
        }

        private static PartialReplanOutcome Replan(Planner planner, ExecutablePlan plan, WorldState state)
        {
            var violation = new PlanValidator().Validate(plan, state).Violation;
            var trigger = violation.Kind == PlanViolationKind.InfeasibleTask ? ReplanTrigger.InfeasibleTask : ReplanTrigger.UnjustifiedMethod;
            return new PartialReplanner(planner, new PlanValidator()).TryReplan(
                plan, new PartialReplanRequest(trigger, plan.ExecutedCount + violation.PlanIndex, violation), state);
        }

        private static string[] Ids(ExecutablePlan plan)
        {
            return plan.Tasks.Select(t => t.Id).ToArray();
        }

        private static MethodDecomposition Record(ExecutablePlan plan, string methodId)
        {
            return plan.Decompositions.Single(d => d.Method.Id == methodId);
        }

        private sealed class OutcomeComparer : System.Collections.IComparer
        {
            public int Compare(object x, object y)
            {
                return x.ToString() == y.ToString() && Flatten(x) == Flatten(y) ? 0 : 1;
            }

            private static string Flatten(object tuple)
            {
                return string.Join("|", tuple.GetType().GetFields().Select(f => f.GetValue(tuple) is string[] array ? string.Join(",", array) : f.GetValue(tuple)?.ToString()));
            }
        }
    }
}
