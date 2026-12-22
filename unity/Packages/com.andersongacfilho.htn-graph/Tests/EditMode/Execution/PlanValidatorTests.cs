namespace HtnGraph.Tests.Execution
{
    using System;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the two-level plan validation.</summary>
    public class PlanValidatorTests
    {
        private static readonly PlanValidator Validator = new PlanValidator();

        /// <summary>An empty plan is valid.</summary>
        [Test]
        public void Validate_EmptyPlan_IsValid()
        {
            Assert.That(Validator.Validate(new PrimitiveTask[0], new MethodDecomposition[0], new WorldState()).IsValid, Is.True);
        }

        /// <summary>The key-door plan is valid from its start state.</summary>
        [Test]
        public void Validate_AllConditionsHold_IsValid()
        {
            var domain = KeyDoorDomain();
            var plan = ExecutablePlan.FromResult(new Planner(domain, new DepthFirstStrategy()).Plan(new ITask[] { domain.GetCompound("escape") }, KeyDoorState()));

            Assert.That(Validator.Validate(plan, KeyDoorState()).IsValid, Is.True);
        }

        /// <summary>A failing primitive precondition is an infeasible task.</summary>
        [Test]
        public void Validate_PrimitivePreconditionFails_ReturnsInfeasibleTask()
        {
            Assert.That(Infeasible().Kind, Is.EqualTo(PlanViolationKind.InfeasibleTask));
        }

        /// <summary>The violation reports the failing task's index.</summary>
        [Test]
        public void Validate_PrimitivePreconditionFails_ReportsPlanIndex()
        {
            Assert.That(Infeasible().PlanIndex, Is.EqualTo(1));
        }

        /// <summary>The failed keys follow declaration order.</summary>
        [Test]
        public void Validate_PrimitivePreconditionFails_ReportsFailedKeys()
        {
            var task = Task("open", Constraint.Named("Ready", c => c.Is("has_key", true).Is("unlocked", true)));
            var violation = Validator.Validate(new[] { task }, new MethodDecomposition[0], State(("has_key", false), ("unlocked", false))).Violation;

            Assert.That(violation.FailedConditionKeys, Is.EqualTo(new[] { "has_key", "unlocked" }));
        }

        /// <summary>A missing key fails a primitive.</summary>
        [Test]
        public void Validate_PrimitiveMissingKey_ReturnsInfeasibleTask()
        {
            var violation = Validator.Validate(new[] { Task("open", Requires("has_key", true)) }, new MethodDecomposition[0], new WorldState()).Violation;

            Assert.That(violation.Kind, Is.EqualTo(PlanViolationKind.InfeasibleTask));
        }

        /// <summary>A later task sees the simulated effect of an earlier one.</summary>
        [Test]
        public void Validate_LaterTaskNeedsEarlierEffect_IsValid()
        {
            var tasks = new[] { Task("pickup", effect: Set("has_key", true, EffectType.PlanOnly)), Task("open", Requires("has_key", true)) };

            Assert.That(Validator.Validate(tasks, new MethodDecomposition[0], State(("has_key", false))).IsValid, Is.True);
        }

        /// <summary>Plan-only and plan-and-execute effects are both simulated.</summary>
        [Test]
        public void Validate_PlanAndExecuteAndPlanOnlyEffects_BothSimulated()
        {
            var tasks = new[]
            {
                Task("a", effect: Set("x", true, EffectType.PlanOnly)),
                Task("b", effect: Set("y", true, EffectType.PlanAndExecute)),
                Task("c", Constraint.Named("Both", c => c.Is("x", true).Is("y", true))),
            };

            Assert.That(Validator.Validate(tasks, new MethodDecomposition[0], new WorldState()).IsValid, Is.True);
        }

        /// <summary>Case 4: a reused primitive targets the compound that produced this occurrence.</summary>
        [Test]
        public void Validate_ReusedPrimitiveInSecondMethod_TargetsSecondCompound()
        {
            var openCrate = Task("open_crate", Requires("has_crowbar", true));
            var violation = Validator.Validate(new[] { openCrate }, new[] { Record("loot_room_b", "pry", 0, 1, 0, true) }, State(("has_crowbar", false))).Violation;

            Assert.That((violation.Kind, violation.ReplanTarget.Id, violation.FailedConditionKeys.Single()), Is.EqualTo((PlanViolationKind.InfeasibleTask, "loot_room_b", "has_crowbar")));
        }

        /// <summary>A primitive outside any record has no target.</summary>
        [Test]
        public void Validate_PrimitiveOutsideAnyRecord_TargetIsNull()
        {
            Assert.That(Infeasible().ReplanTarget, Is.Null);
        }

        /// <summary>An unopened method's failing precondition is an unjustified method.</summary>
        [Test]
        public void Validate_UnopenedMethodPreconditionFails_ReturnsUnjustifiedMethod()
        {
            var record = Record("take_cover", "run_and_hide", 0, 1, 0, false, pre: Requires("enemy_visible", true));

            Assert.That(Validator.Validate(new[] { Task("run") }, new[] { record }, State(("enemy_visible", false))).Violation.Kind, Is.EqualTo(PlanViolationKind.UnjustifiedMethod));
        }

        /// <summary>Case 6: an opened method is not checked against its preconditions.</summary>
        [Test]
        public void Validate_OpenedMethodPreconditionFails_IsValid()
        {
            var record = Record("take_cover", "run_and_hide", 0, 2, 0, true, pre: Requires("enemy_visible", true));

            Assert.That(Validator.Validate(new[] { Task("run_to_cover"), Task("crouch") }, new[] { record }, State(("enemy_visible", false))).IsValid, Is.True);
        }

        /// <summary>Case 3: an opened method's failing invariant is an unjustified method.</summary>
        [Test]
        public void Validate_OpenedMethodInvariantFails_ReturnsUnjustifiedMethod()
        {
            var record = Record("reach_exit", "safe_route", 0, 2, 0, true, inv: Requires("route_is_dangerous", true));
            var violation = Validator.Validate(new[] { Task("take_detour"), Task("cross_detour") }, new[] { record }, State(("route_is_dangerous", false))).Violation;

            Assert.That((violation.Kind, violation.PlanIndex, violation.ReplanTarget.Id, violation.FailedConditionKeys.Single()), Is.EqualTo((PlanViolationKind.UnjustifiedMethod, 0, "reach_exit", "route_is_dangerous")));
        }

        /// <summary>An unopened method's invariants are checked too.</summary>
        [Test]
        public void Validate_UnopenedMethodInvariantFails_ReturnsUnjustifiedMethod()
        {
            var record = Record("reach_exit", "safe_route", 0, 1, 0, false, inv: Requires("route_is_dangerous", true));

            Assert.That(Validator.Validate(new[] { Task("go") }, new[] { record }, State(("route_is_dangerous", false))).Violation.Kind, Is.EqualTo(PlanViolationKind.UnjustifiedMethod));
        }

        /// <summary>The unjustified violation names the method.</summary>
        [Test]
        public void Validate_UnjustifiedMethod_ReportsMethod()
        {
            var record = Record("reach_exit", "safe_route", 0, 1, 0, true, inv: Requires("route_is_dangerous", true));

            Assert.That(Validator.Validate(new[] { Task("go") }, new[] { record }, State(("route_is_dangerous", false))).Violation.Method.Id, Is.EqualTo("reach_exit.safe_route"));
        }

        /// <summary>Failed conditions list preconditions before invariants.</summary>
        [Test]
        public void Validate_UnjustifiedMethod_FailedConditionsListPreconditionsBeforeInvariants()
        {
            var record = Record("reach_exit", "safe_route", 0, 1, 0, false, pre: Requires("a", true), inv: Requires("b", true));
            var violation = Validator.Validate(new[] { Task("go") }, new[] { record }, State(("a", false), ("b", false))).Violation;

            Assert.That(violation.FailedConditions.Select(c => c.Condition.Key), Is.EqualTo(new[] { "a", "b" }));
        }

        /// <summary>Case 10: the outer record is checked first.</summary>
        [Test]
        public void Validate_OuterAndInnerOpenAtSameIndex_ReportsOuterFirst()
        {
            Assert.That(CaseTen().Method.Id, Is.EqualTo("patrol.night_shift"));
        }

        /// <summary>Case 10: an unjustified method targets its own compound.</summary>
        [Test]
        public void Validate_InnerMethodContainsIndex_UnjustifiedTargetsOwnCompound()
        {
            Assert.That(CaseTen().ReplanTarget.Id, Is.EqualTo("patrol"));
        }

        /// <summary>Case 7: an empty span at the cursor is checked by its preconditions.</summary>
        [Test]
        public void Validate_EmptySpanAtCursor_CheckedByPreconditions()
        {
            var records = new[] { Record("ensure_armed", "already_armed", 0, 0, 1, false, pre: Requires("armed", true)), Record("strike_target", "strike", 0, 1, 1, false) };
            var violation = Validator.Validate(new[] { Task("strike") }, records, State(("armed", false))).Violation;

            Assert.That((violation.Method.Id, violation.PlanIndex, violation.ReplanTarget.Id), Is.EqualTo(("ensure_armed.already_armed", 0, "ensure_armed")));
        }

        /// <summary>A trailing empty span is checked at index equal to the count.</summary>
        [Test]
        public void Validate_TrailingEmptySpanFails_ReportsIndexEqualToCount()
        {
            var record = Record("finish", "check", 1, 1, 0, false, pre: Requires("done", true));

            Assert.That(Validator.Validate(new[] { Task("work") }, new[] { record }, State(("done", false))).Violation.PlanIndex, Is.EqualTo(1));
        }

        /// <summary>A method is checked before the task at the same index.</summary>
        [Test]
        public void Validate_MethodCheckedBeforeTaskAtSameIndex()
        {
            var record = Record("go", "now", 0, 1, 0, false, pre: Requires("ready", true));
            var violation = Validator.Validate(new[] { Task("act", Requires("able", true)) }, new[] { record }, new WorldState()).Violation;

            Assert.That(violation.Kind, Is.EqualTo(PlanViolationKind.UnjustifiedMethod));
        }

        /// <summary>The state before the violation holds the earlier effects.</summary>
        [Test]
        public void Validate_Violation_StateBeforeViolationHoldsEarlierEffects()
        {
            Assert.That(Infeasible().StateBeforeViolation["walked"], Is.EqualTo(WorldValue.FromBool(true)));
        }

        /// <summary>The state before the violation is a snapshot.</summary>
        [Test]
        public void Validate_Violation_StateBeforeViolationIsSnapshot()
        {
            var snapshot = (WorldState)Infeasible().StateBeforeViolation;
            var copy = snapshot.Copy();
            copy.Set("walked", false);

            Assert.That(snapshot["walked"], Is.EqualTo(WorldValue.FromBool(true)));
        }

        /// <summary>The input state is never written.</summary>
        [Test]
        public void Validate_AnyPlan_LeavesInputStateUnchanged()
        {
            var state = State(("has_key", false));
            Validator.Validate(new[] { Task("pickup", effect: Set("has_key", true, EffectType.PlanOnly)) }, new MethodDecomposition[0], state);

            Assert.That(state["has_key"], Is.EqualTo(WorldValue.FromBool(false)));
        }

        /// <summary>The executable plan overload validates the remaining parts.</summary>
        [Test]
        public void Validate_ExecutablePlanOverload_UsesRemainingParts()
        {
            var plan = new ExecutablePlan(new[] { Task("done"), Task("open", Requires("has_key", true)) }, new MethodDecomposition[0]).Advance();

            Assert.That(Validator.Validate(plan, new WorldState()).Violation.PlanIndex, Is.EqualTo(0));
        }

        /// <summary>A record beyond the remaining tasks is rejected.</summary>
        [Test]
        public void Validate_RecordBeyondPlan_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Validator.Validate(new[] { Task("a") }, new[] { Record("go", "now", 0, 2, 0, false) }, new WorldState()));
        }

        /// <summary>An effect error propagates.</summary>
        [Test]
        public void Validate_EffectThrows_PropagatesException()
        {
            var flip = Task("flip", effect: new EffectSet("Flip", EffectType.PlanOnly, new Effect("count", EffectOperator.Not)));

            Assert.Throws<WorldValueException>(() => Validator.Validate(new[] { flip }, new MethodDecomposition[0], State(("count", 1))));
        }

        private static PlanViolation Infeasible()
        {
            var tasks = new[] { Task("walk", effect: Set("walked", true, EffectType.PlanOnly)), Task("open", Requires("has_key", true)) };
            return Validator.Validate(tasks, new MethodDecomposition[0], State(("has_key", false))).Violation;
        }

        private static PlanViolation CaseTen()
        {
            var records = new[]
            {
                Record("check_area", "sweep", 0, 1, 1, true, inv: Requires("is_night", true)),
                Record("patrol", "night_shift", 0, 1, 0, true, inv: Requires("is_night", true)),
            };
            return Validator.Validate(new[] { Task("walk_south") }, records, State(("is_night", false))).Violation;
        }

        private static MethodDecomposition Record(
            string compoundId, string methodName, int start, int end, int depth, bool opened, Constraint pre = null, Constraint inv = null)
        {
            var compound = new CompoundTask(compoundId, compoundId);
            var method = new Method(
                compoundId + "." + methodName,
                methodName,
                pre == null ? new Constraint[0] : new[] { pre },
                new ITask[0],
                inv == null ? null : new[] { inv });
            return new MethodDecomposition(method, compound, start, end, depth, new[] { method }, new Method[0], opened);
        }

        private static PrimitiveTask Task(string id, Constraint precondition = null, EffectSet effect = null)
        {
            return new PrimitiveTask(id, id, "test." + id, precondition == null ? null : new[] { precondition }, effect == null ? null : new[] { effect });
        }

        private static Constraint Requires(string key, WorldValue value)
        {
            return Constraint.Named(key + " is " + value, c => c.Is(key, value));
        }

        private static EffectSet Set(string key, WorldValue value, EffectType type)
        {
            return new EffectSet("Set " + key, type, new Effect(key, EffectOperator.Set, value));
        }

        private static WorldState State(params (string Key, WorldValue Value)[] entries)
        {
            var state = new WorldState();
            foreach (var (key, value) in entries)
            {
                state.Set(key, value);
            }

            return state;
        }

        private static HtnGraph.Domain.Domain KeyDoorDomain()
        {
            var goToKey = Task("go_to_key");
            var pickupKey = Task("pickup_key", effect: Set("has_key", true, EffectType.PlanOnly));
            var goToDoor = Task("go_to_door");
            var openDoor = Task("open_door", Requires("has_key", true), Set("door_open", true, EffectType.PlanOnly));
            var goToGoal = Task("go_to_goal", Requires("door_open", true));
            var ensureHasKey = new CompoundTask("ensure_has_key", "Ensure has key");
            ensureHasKey.AddMethod(new Method("ensure_has_key.acquire_key", "Acquire", new[] { Requires("has_key", false) }, new ITask[] { goToKey, pickupKey }));
            var ensureDoorOpen = new CompoundTask("ensure_door_open", "Ensure door open");
            ensureDoorOpen.AddMethod(new Method("ensure_door_open.open_door", "Open", new[] { Requires("door_open", false) }, new ITask[] { goToDoor, openDoor }));
            var escape = new CompoundTask("escape", "Escape");
            escape.AddMethod(new Method("escape.prepare_and_exit", "Exit", new Constraint[0], new ITask[] { ensureHasKey, ensureDoorOpen, goToGoal }));
            return new HtnGraph.Domain.Domain("key_door", "Key door", new[] { escape });
        }

        private static WorldState KeyDoorState()
        {
            return State(("has_key", false), ("door_open", false));
        }
    }
}
