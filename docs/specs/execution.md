# Execution

## Scope

How an agent holds and runs a plan: the executable plan with its cursor and opened methods (#19), and
the two-level validation of the remaining plan (#20). Actions (#21), the agent tick loop (#22), shared facts and the planning queue
(#23), authority (#24), partial replanning (#35) and the replan policy (#36) extend this file.

## Concepts

- **Executable plan**: the planned primitive tasks, the decomposition records that produced them and a
  cursor; immutable, replaced at each step by the agent. Executed tasks stay in the list because the
  records point at plan positions; the cursor moves instead.
- **Opened method**: a method whose span execution has entered; it is validated by its invariants
  only (#20), because its own subtasks may already have changed what its preconditions required.

## Behavior

### Executable plan

1. A new plan has its cursor at the first task, not started. The empty plan has no tasks and no
   records, is complete and has no current task; it is one shared immutable value.
2. A plan built from a planning result holds the result's tasks and records.
3. Advancing returns a plan with the cursor one further and the next task not started; starting
   returns a plan with the current task running and the same cursor. Neither changes the receiver;
   starting a started plan gives an equal plan.
4. The remaining tasks are the tasks from the cursor on.
5. The remaining records, with cursor `c`, keep each record whose span ends after `c`, or whose span
   is empty exactly at `c`. Each kept record is rebased to `[max(start - c, 0), end - c)` and flagged
   opened or not (rule 6); the planner's post-order is kept.
6. A record is opened when its span starts before the cursor, or when the current task has started
   and the span starts at the cursor and is not empty. So a method opens when its first primitive
   starts running, not when it succeeds; a span starting later is not opened; and an empty span
   holds no task to start: at the cursor it is not opened and stays subject to its preconditions
   (#20, conformance case 7), and once the cursor passes it, it is dropped.
7. Plan `[walk, strike]` with records `approach.walk [0,1)`, `ensure_armed.already_armed [1,1)`,
   `strike_target.strike [1,2)` (conformance case 7):
   - cursor 0, not started: all three kept, none opened;
   - cursor 0, started: `approach.walk` opened, the others not;
   - cursor 1, not started: `approach.walk` dropped; `already_armed` kept as `[0,0)`, not opened;
     `strike` kept as `[0,1)`, not opened;
   - cursor 1, started: `strike` opened; `already_armed` still not opened;
   - cursor 2: no record remains and the plan is complete.
8. Plan `[walk_north, walk_south]` with records `check_area.sweep [0,2) depth 1` and
   `patrol.night_shift [0,2) depth 0` (conformance case 10): at cursor 1 both are kept, rebased to
   `[0,1)`, both opened.
9. The current task is the task at the cursor, or none when the plan is complete.
10. The plan refers to the domain's tasks and the planner's records; it never copies domain objects.
11. Plans compare by reference; their observable properties are what tests compare.

### Plan validation

12. Validation copies the given state once into a simulated state; the given state is never written.
13. Records are grouped by the position where they open; inside a group, outer methods come first
    (by depth, keeping the planner's order on ties).
14. For each remaining position, in order:
    1. the records opening there are checked in group order: an opened record against its method's
       invariants only, an unopened one against its preconditions and then its invariants. The first
       that fails is an **unjustified method** at that position, whose target to decompose again is
       the record's own compound. The report lists the failed conditions of the checked list
       (preconditions then invariants, or invariants only) and their distinct keys; a missing key
       counts as failed;
    2. the primitive's preconditions are checked; failing is an **infeasible task** at that position,
       reporting its failed preconditions, with the target taken from the innermost record containing
       the position (the first in list order on a tie), or none when no record contains it;
    3. the primitive's effects apply to the simulated state, every set whatever its type.
15. After the last task, the records opening at the end of the plan (empty spans there) are checked
    the same way.
16. The first violation stops validation. Its state is a snapshot of the simulated state at that
    moment (with the effects of the earlier positions), independent of later changes.
17. The running primitive is position 0 and is validated like any other: its preconditions are
    rechecked while it runs, as in the spec (the design leaves the alternative open).
18. An unjustified method always targets its own compound, even when a deeper record contains the
    position (conformance case 10); an infeasible task takes its target from the records, so a
    primitive reused by two methods points at the compound that produced this occurrence (case 4).
19. With no remaining task and no record, the plan is valid.
20. Worked examples:
    - case 3: remaining `[take_detour, cross_detour]`, record `reach_exit.safe_route [0,2)` opened,
      `route_is_dangerous` now false: unjustified method at 0, target `reach_exit`, keys
      `[route_is_dangerous]`;
    - case 4: remaining `[open_crate]`, record `loot_room_b.pry [0,1)` opened, `has_crowbar` false:
      infeasible task at 0, target `loot_room_b`, keys `[has_crowbar]`;
    - case 6: remaining `[run_to_cover, crouch]`, record `take_cover.run_and_hide [0,2)` opened
      because `run_to_cover` runs; its precondition `enemy_visible` became false: valid;
    - case 7: remaining `[strike]`, records `ensure_armed.already_armed [0,0)` and
      `strike_target.strike [0,1)`, both not opened, `armed` false: unjustified method on
      `already_armed` at 0, target `ensure_armed`, keys `[armed]`;
    - case 10: remaining `[walk_south]`, records `check_area.sweep [0,1) depth 1` and
      `patrol.night_shift [0,1) depth 0`, both opened, `is_night` false: unjustified method on
      `patrol.night_shift`, target `patrol`.
21. Errors from conditions or effects propagate unchanged.
22. One state copy per call plus one snapshot when a violation is found.

## Errors

- Advancing or starting a complete plan: `The plan has no current task.`
- A record spanning beyond the tasks: `Decomposition of method '<id>' spans [<start>,<end>) outside
  a plan of <count> tasks.`; missing lists or elements are programming errors.
- Validating a record spanning beyond the remaining tasks: `Decomposition of method '<id>' spans
  [<start>,<end>) outside a remaining plan of <count> tasks.`

## Divergences

- [D-C13-1](divergences.md): the plan holds primitive tasks only.
- [D-C13-2](divergences.md): advancing or starting a finished plan fails.
- [D-C14-1](divergences.md): violations report each failed condition, not only keys.
- [D-C14-2](divergences.md): an infeasible-task violation names the primitive.
- [D-C14-3](divergences.md): validation applies effects to one simulated copy.
- [D-C5-4](divergences.md): a precondition and an invariant on the same key are both checked.

## Engine notes

### Unity

- `HtnGraph.Execution.ExecutablePlan` with `Empty`, `FromResult`, `Tasks`, `Decompositions`,
  `ExecutedCount`, `CurrentStarted`, `IsComplete`, `Current`, `RemainingTasks`,
  `RemainingDecompositions`, `Advance()`, `StartCurrent()` and `IsOpened(record)`. A complete plan
  throws `InvalidOperationException`; a bad span throws `ArgumentOutOfRangeException`.
- `PlanValidator.Validate(remainingTasks, remainingDecompositions, state)` or
  `Validate(plan, state)` returns `PlanValidation` (`Valid`, `Violation`, `IsValid`);
  `PlanViolation` has `Kind` (`PlanViolationKind.InfeasibleTask` or `UnjustifiedMethod`, written
  `INFEASIBLE_TASK` and `UNJUSTIFIED_METHOD` in fixtures), `PlanIndex`, `StateBeforeViolation`,
  `ReplanTarget`, `Method`, `Task`, `FailedConditions` and `FailedConditionKeys`. The validator is
  stateless and may serve every agent.
