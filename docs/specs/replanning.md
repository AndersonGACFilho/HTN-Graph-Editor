# Replanning

## Scope

How the agent repairs a plan that stopped being valid (#35): partial replanning redecomposes the
lowest violated ancestor from the simulated state at its slice boundary, splices the result in,
revalidates and climbs one level when that fails; the root is the last level, so a full replan is
the extreme case. `ReplanMode.Full` keeps the spec's behavior (always replan from the roots). The
replan policy that may defer unjustified-method replans comes with #36.

## Concepts

- **Target**: the decomposition record whose method is redecomposed.
- **Boundary**: where the new slice starts: the record's start, or the cursor when the method is
  already open, since executed tasks cannot be undone.
- **Splice**: replacing the target's slice and records with the redecomposition, keeping every
  other record consistent.

Positions are absolute plan positions; `c` is the cursor.

## Behavior

1. With `Partial` (the default): `NoPlan` and `PlanCompleted` replan fully; an `InfeasibleTask` or
   `UnjustifiedMethod` found by validation replans partially in the same tick; a failed action keeps
   the plan and the next tick serves `(ActionFailed, c)` before validation; `RootTasksChanged` and
   `Requested` replan fully after aborting the running action. With `Full`, a failed action clears
   the plan, as in the spec.
2. **First target.** `InfeasibleTask` at remaining index `i`: the innermost record whose slice
   contains `c + i`. `UnjustifiedMethod`: the record of the violation's method and compound whose
   rebased start is the violation's index (the outermost if several). `ActionFailed`: the innermost
   record containing `c`. No such record: full replan.
3. **Attempt.** The boundary is `b = max(start, c)`. The boundary state is a copy of the current
   state with the planning effects of tasks `[c, b)` applied in order, never the current state when
   `b > c`. Only the target's method is excluded, and only in this attempt. The target compound is
   decomposed from the boundary state with that method removed from its top-level feasible list
   (nested occurrences keep it); each call counts as a plan built. No decomposition: climb.
4. **Splice.** With a sub-plan of `m` tasks and `delta = m − (end − b)`: tasks become
   `tasks[0, b) + sub-plan + tasks[end, n)`, and `tasks[b, end)` are the discarded tasks. The target
   and its descendants (the contiguous run of deeper records just before it in the record list) are
   replaced, at that list position, by the sub-plan's records offset by `b` in position and by the
   target's depth. An ancestor (after the target in the list, shallower, containing its slice) grows
   by `delta`; a record starting at or after the target's end shifts by `delta`; any other record is
   unchanged. The cursor stays. When `b = c` and the current task had started, the running action is
   replaced: it is aborted and the new plan's current task is not started. When `b > c` the running
   action continues.
5. **Revalidate and climb.** The spliced plan is validated from the current state. A violation
   discards the splice and climbs to the target's parent (the first later record one level up that
   contains its slice), up to and including the root. When the root attempt fails, the agent replans
   fully; when that fails too, it stops with `NoPlan`.
6. A partial replan keeps the plan's unplanned roots; the next full replan plans them again.
7. **Events.** On success "plan decided" carries only the inserted records, in absolute positions;
   records of failed attempts never reach it. "Plan built" is raised by every decomposition attempt,
   so a planning-cost recorder counts attempts as plans built (its replan count counts attempts); the
   number of repairs is the number of tick results whose `Replan` is not null.
8. Every replan, full or partial, is described by a `ReplanRecord`: trigger, scope, violation,
   target compound, levels climbed, the method excluded in each attempt, splice start, discarded
   tasks and inserted count. A full replan after failed attempts keeps their exclusions.
9. Logging adds, at Info: `Partial replan: <trigger> -> <compound> (level <k>), excluded <methodId>,
   spliced <removed> -> <inserted> at <b>`.
10. Same plan, request, state and strategy give the same outcome.
11. Worked example: `deliver.by_hand` = `[get_package, carry, drop]`; `get_package` offers
    `from_shelf` = `[go_shelf, pick]` and `from_truck` = `[go_truck, pick]`. The plan is
    `[go_shelf, pick, carry, drop]` with records `get_package.from_shelf [0,2) d1` and
    `deliver.by_hand [0,4) d0`; `go_shelf` runs. The shelf gets blocked: `InfeasibleTask` at 0, target
    `from_shelf`, `b = 0`, `from_shelf` excluded, and `get_package` decomposes to `[go_truck, pick]`.
    The new plan is `[go_truck, pick, carry, drop]` with `get_package.from_truck [0,2) d1` and
    `deliver.by_hand [0,4) d0`; `go_shelf` is aborted; scope partial, no level climbed.
12. Climb to failure: when the truck is away too, the first attempt fails; climbing to `deliver`
    excludes `by_hand`, its only method, which fails; the full replan finds no plan; the agent stops
    with `NoPlan`.
13. Boundary state: in `[unlock, open, enter]`, `unlock` sets `unlocked` and `pass.push` produced
    `[open, enter]` at `[1,3)`. When `enter` becomes infeasible the target is `pass` with `b = 1`;
    the boundary state has `unlocked = true`, so `pass.kick` (which requires it) is feasible, though
    planning from the current state would reject it.

## Errors

- A request position outside the plan: `Replan position <p> is outside the plan of <n> tasks.`
- A request trigger other than `InfeasibleTask`, `UnjustifiedMethod` or `ActionFailed` is a
  programming error, as are null arguments. Effect errors propagate.

## Divergences

- [D-C30-1](divergences.md): partial replanning by default; `Full` reproduces the spec.
- [D-C30-2](divergences.md): `Planner.Decompose` with excluded methods.

## Engine notes

### Unity

- `ReplanMode`, `ReplanScope`, `ReplanRecord`, `PartialReplanRequest`, `PartialReplanOutcome` and
  `PartialReplanner(planner, validator)` in `HtnGraph.Execution`; `Planner.Decompose(task, state,
  excludedMethodIds)`; `HtnAgentOptions.ReplanMode` (default `Partial`); `AgentTickResult.Replan`
  and `PlanChange.Replan`. Conformance fixtures may set `"replanMode": "full" | "partial"` (default
  `"full"`).
