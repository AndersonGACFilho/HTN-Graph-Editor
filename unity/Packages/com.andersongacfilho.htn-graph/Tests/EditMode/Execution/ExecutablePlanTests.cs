namespace HtnGraph.Tests.Execution
{
    using System;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the executable plan: cursor, immutability and remaining records.</summary>
    public class ExecutablePlanTests
    {
        private static readonly PrimitiveTask Walk = new PrimitiveTask("walk", "Walk", "test.walk");
        private static readonly PrimitiveTask Strike = new PrimitiveTask("strike", "Strike", "test.strike");
        private static readonly MethodDecomposition Approach = Record("approach", "walk", 0, 1, 0);
        private static readonly MethodDecomposition AlreadyArmed = Record("ensure_armed", "already_armed", 1, 1, 0);
        private static readonly MethodDecomposition StrikeTarget = Record("strike_target", "strike", 1, 2, 0);

        /// <summary>The empty plan is complete.</summary>
        [Test]
        public void Empty_IsComplete_ReturnsTrue()
        {
            Assert.That(ExecutablePlan.Empty.IsComplete, Is.True);
        }

        /// <summary>The empty plan has no current task.</summary>
        [Test]
        public void Empty_Current_IsNull()
        {
            Assert.That(ExecutablePlan.Empty.Current, Is.Null);
        }

        /// <summary>A new plan's cursor is 0.</summary>
        [Test]
        public void Constructor_NewPlan_CursorIsZero()
        {
            Assert.That(CaseSeven().ExecutedCount, Is.EqualTo(0));
        }

        /// <summary>A new plan's current task has not started.</summary>
        [Test]
        public void Constructor_NewPlan_CurrentNotStarted()
        {
            Assert.That(CaseSeven().CurrentStarted, Is.False);
        }

        /// <summary>A span beyond the tasks is rejected.</summary>
        [Test]
        public void Constructor_SpanBeyondTasks_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExecutablePlan(new[] { Walk }, new[] { StrikeTarget }));
        }

        /// <summary>Advance moves the cursor by one.</summary>
        [Test]
        public void Advance_MovesCursorByOne()
        {
            Assert.That(CaseSeven().Advance().ExecutedCount, Is.EqualTo(1));
        }

        /// <summary>Advance clears the started flag.</summary>
        [Test]
        public void Advance_ResetsCurrentStarted()
        {
            Assert.That(CaseSeven().StartCurrent().Advance().CurrentStarted, Is.False);
        }

        /// <summary>Advance leaves the receiver unchanged.</summary>
        [Test]
        public void Advance_LeavesReceiverUnchanged()
        {
            var plan = CaseSeven();
            plan.Advance();

            Assert.That(plan.ExecutedCount, Is.EqualTo(0));
        }

        /// <summary>Advancing a complete plan fails.</summary>
        [Test]
        public void Advance_CompletePlan_ThrowsInvalidOperationException()
        {
            Assert.That(() => ExecutablePlan.Empty.Advance(), Throws.InvalidOperationException.With.Message.EqualTo("The plan has no current task."));
        }

        /// <summary>StartCurrent sets the started flag.</summary>
        [Test]
        public void StartCurrent_SetsCurrentStarted()
        {
            Assert.That(CaseSeven().StartCurrent().CurrentStarted, Is.True);
        }

        /// <summary>Starting on a complete plan fails.</summary>
        [Test]
        public void StartCurrent_CompletePlan_ThrowsInvalidOperationException()
        {
            Assert.Throws<InvalidOperationException>(() => ExecutablePlan.Empty.StartCurrent());
        }

        /// <summary>Remaining tasks start at the cursor.</summary>
        [Test]
        public void RemainingTasks_AfterAdvance_StartsAtCursor()
        {
            Assert.That(CaseSeven().Advance().RemainingTasks, Is.EqualTo(new[] { Strike }));
        }

        /// <summary>Cursor 1: a span ending at the cursor is dropped.</summary>
        [Test]
        public void RemainingDecompositions_SpanBeforeCursor_IsDropped()
        {
            Assert.That(Methods(CaseSeven().Advance()), Is.EqualTo(new[] { "ensure_armed.already_armed", "strike_target.strike" }));
        }

        /// <summary>Cursor 1: an empty span at the cursor is kept as [0,0).</summary>
        [Test]
        public void RemainingDecompositions_EmptySpanAtCursor_IsKept()
        {
            Assert.That(Find(CaseSeven().Advance(), "ensure_armed.already_armed").ToString(), Is.EqualTo("ensure_armed.already_armed [0,0) depth 0"));
        }

        /// <summary>Cursor 1 started: an empty span at the cursor is not opened.</summary>
        [Test]
        public void RemainingDecompositions_EmptySpanAtCursor_IsNotOpened()
        {
            Assert.That(Find(CaseSeven().Advance().StartCurrent(), "ensure_armed.already_armed").Opened, Is.False);
        }

        /// <summary>An empty span left behind the cursor is dropped.</summary>
        [Test]
        public void RemainingDecompositions_EmptySpanBeforeCursor_IsDropped()
        {
            Assert.That(CaseSeven().Advance().Advance().RemainingDecompositions, Is.Empty);
        }

        /// <summary>A span starting at a started cursor is opened.</summary>
        [Test]
        public void RemainingDecompositions_SpanStartingAtStartedCursor_IsOpened()
        {
            Assert.That(Find(CaseSeven().StartCurrent(), "approach.walk").Opened, Is.True);
        }

        /// <summary>A span starting at an unstarted cursor is not opened.</summary>
        [Test]
        public void RemainingDecompositions_SpanStartingAtUnstartedCursor_IsNotOpened()
        {
            Assert.That(Find(CaseSeven(), "approach.walk").Opened, Is.False);
        }

        /// <summary>A span started before the cursor is opened.</summary>
        [Test]
        public void RemainingDecompositions_SpanStartedBeforeCursor_IsOpened()
        {
            Assert.That(CaseTen().Advance().RemainingDecompositions.All(r => r.Opened), Is.True);
        }

        /// <summary>A span starting after the cursor is not opened.</summary>
        [Test]
        public void RemainingDecompositions_SpanStartingAfterCursor_IsNotOpened()
        {
            Assert.That(Find(CaseSeven().StartCurrent(), "strike_target.strike").Opened, Is.False);
        }

        /// <summary>Nested spans are rebased to start at 0.</summary>
        [Test]
        public void RemainingDecompositions_NestedSpans_RebasedToZero()
        {
            var spans = CaseTen().Advance().RemainingDecompositions.Select(r => (r.StartIndex, r.EndIndex));

            Assert.That(spans, Is.EqualTo(new[] { (0, 1), (0, 1) }));
        }

        /// <summary>Nested spans are both opened.</summary>
        [Test]
        public void RemainingDecompositions_NestedSpans_BothOpened()
        {
            Assert.That(CaseTen().Advance().RemainingDecompositions.Count(r => r.Opened), Is.EqualTo(2));
        }

        /// <summary>The planner's post-order is kept.</summary>
        [Test]
        public void RemainingDecompositions_KeepsPlannerOrder()
        {
            Assert.That(Methods(CaseTen()), Is.EqualTo(new[] { "check_area.sweep", "patrol.night_shift" }));
        }

        /// <summary>FromResult copies the tasks and records of a planning result.</summary>
        [Test]
        public void FromResult_CopiesTasksAndRecords()
        {
            var step = new PrimitiveTask("step", "Step", "test.step");
            var compound = new CompoundTask("go", "Go");
            compound.AddMethod(new Method("go.now", "Now", new Constraint[0], new ITask[] { step }));
            var domain = new HtnGraph.Domain.Domain("test", "Test", new[] { compound });
            var result = new Planner(domain, new DepthFirstStrategy()).Plan(new ITask[] { compound }, new WorldState());

            Assert.That(ExecutablePlan.FromResult(result).Decompositions, Is.EqualTo(result.Decompositions));
        }

        private static ExecutablePlan CaseSeven()
        {
            return new ExecutablePlan(new[] { Walk, Strike }, new[] { Approach, AlreadyArmed, StrikeTarget });
        }

        private static ExecutablePlan CaseTen()
        {
            var north = new PrimitiveTask("walk_north", "Walk north", "test.walk");
            var south = new PrimitiveTask("walk_south", "Walk south", "test.walk");
            return new ExecutablePlan(new[] { north, south }, new[] { Record("check_area", "sweep", 0, 2, 1), Record("patrol", "night_shift", 0, 2, 0) });
        }

        private static MethodDecomposition Record(string compoundId, string methodName, int start, int end, int depth)
        {
            var compound = new CompoundTask(compoundId, compoundId);
            var method = new Method(compoundId + "." + methodName, methodName, new Constraint[0], new ITask[0]);
            return new MethodDecomposition(method, compound, start, end, depth, new[] { method }, new Method[0]);
        }

        private static string[] Methods(ExecutablePlan plan)
        {
            return plan.RemainingDecompositions.Select(r => r.Method.Id).ToArray();
        }

        private static MethodDecomposition Find(ExecutablePlan plan, string methodId)
        {
            return plan.RemainingDecompositions.Single(r => r.Method.Id == methodId);
        }
    }
}
