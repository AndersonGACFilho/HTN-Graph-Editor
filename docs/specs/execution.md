# Execution

## Scope

How an agent holds and runs a plan: the executable plan with its cursor and opened methods (#19),
the two-level validation of the remaining plan (#20), the actions that run primitive tasks (#21),
the agent tick loop (#22), and shared facts with the planning queue (#23). Authority (#24),
partial replanning (#35) and the replan policy (#36) extend this file; the native core's executable
plan and validation with their Unity and Unreal adapters (#66), and its agent, actions, shared facts and
planning queue with their adapters (#68), are in the engine notes.

## Concepts

- **Executable plan**: the planned primitive tasks, the decomposition records that produced them and a
  cursor; immutable, replaced at each step by the agent. Executed tasks stay in the list because the
  records point at plan positions; the cursor moves instead.
- **Opened method**: a method whose span execution has entered; it is validated by its invariants
  only (#20), because its own subtasks may already have changed what its preconditions required.
- **Action**: the code that runs a primitive task, ticked once per agent tick until it returns
  `Success` or `Failure`. A primitive names its action by a stable ID; each agent resolves the ID
  through a registry and reuses instances from its own pool.
- **Agent context**: what an action sees of its agent: the blackboard, a seeded generator, the tick
  index and delta time, and runtime services (explicit registrations, then an engine fallback).
- **Agent**: owns one planner, one blackboard, one action pool and the plan it executes. The
  ordered root tasks come from game code or a layer above (for example a Behavior Tree), which may
  replace them at any time; the planner never chooses what the agent pursues.
- **Replan trigger**: why the agent builds a new plan: `NoPlan`, `PlanCompleted`, `ActionFailed`,
  `InfeasibleTask`, `UnjustifiedMethod`, `Requested` or `RootTasksChanged`.
- **Stop reason**: why the agent stopped: `GoalReached`, `NoPlan` or `Stalled`.
- **Shared fact**: a key and value published on a channel to every agent listening to it; each agent
  writes it into its own blackboard. There is no global blackboard.
- **Planning queue**: defers replans beyond a per-frame budget (plans or milliseconds) to later
  frames. Channels and queues belong to one world, never to the process.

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

### Actions

The lifecycle of one execution (`ActionExecution`):

| Call | When | How often |
|------|------|-----------|
| `OnStart(context)` | First tick of the execution, before `Tick` | Once |
| `Tick(context)` | Every agent tick while the execution runs | Once per agent tick |
| `OnEnd(context, status)` | Right after a tick returns `Success` or `Failure` | At most once |
| `OnAbort(context)` | The running execution is interrupted | At most once, never with `OnEnd` |

23. A new execution is not started. The first tick calls `OnStart`, marks it running and calls
    `Tick` in the same call. `Running` keeps it running; `Success` or `Failure` calls `OnEnd` with
    that status and ends it.
24. Abort on a running execution calls `OnAbort` and returns true; on an execution not started,
    ended or aborted it calls nothing and returns false. Every `OnStart` is followed by exactly
    one of `OnEnd` or `OnAbort`.
25. If `OnStart` throws, the execution stays not started; if `Tick` throws, it stays running (a
    later abort calls `OnAbort`); if `OnEnd` throws, it is ended. The exception propagates.
26. A tick returning a status outside `Running`, `Success` and `Failure` fails. Ticking an ended or
    aborted execution fails.
27. **One step per tick.** An action advances the world by at most one step per tick, and an action
    that cannot make progress returns `Failure` instead of `Running` forever. The core cannot
    check this; it is the contract of every action.
28. The four calls of one execution receive the same context.
29. Action IDs are lowercase segments of letters, digits and underscores joined by dots, with at
    least two segments (`htn.navigate_to`). Registering an ID twice fails, except registering the
    same class twice, which is a no-op.
30. A class is registered by its `[HtnAction("id")]` attribute and its public parameterless
    constructor. Discovery over a list of types registers every concrete action class carrying the
    attribute, in order, and skips the others; reflection over assemblies is the caller's job.
31. A lambda bound with `PrimitiveBuilder.Do(tick)` gets the ID `inline.` followed by the primitive
    ID with `/` replaced by `.` (`combat/aim` gives `inline.combat.aim`). A successful build lists
    the lambdas in `DomainBuilder.InlineActions`; registering them again from the same definitions
    is a no-op, so several agents may share one registry.
32. Creating an instance calls the factory every time; the registry never caches instances.
33. A pool keeps up to its capacity of idle instances per ID (4 by default) and drops the rest.
    Instances return after `OnEnd` or `OnAbort`, so `OnStart` resets per-execution state. Each
    agent owns its pool.
34. Services resolve from explicit registrations first, then from the fallback, whose result is
    accepted only when it is a non-null instance of the requested type.
35. Actions may write the blackboard; the agent treats those writes like any other change (#22).
    Action parameters are passed by the factory in code until the asset format (#42).

### Agent tick

Each tick of a running agent goes through these steps in order:

| Step | What happens |
|------|--------------|
| Authority | Without authority the tick does nothing else ([networking.md](networking.md)). |
| Observe | A blackboard version different from the last one seen is a change (the first tick always is). |
| Goal | A satisfied goal aborts the running action, empties the plan and stops with `GoalReached`. |
| Decide | First match: a pending request; a complete plan; a violation found by validation, when due. |
| Replan | Abort the running action, plan from the roots, raise `PlanChanged`; an empty plan stops with `NoPlan`. |
| Execute | Tick the current primitive's action once. |
| Stall | Count consecutive `Failure` statuses; reaching the limit stops with `Stalled`. |
| Report | Build the tick result and raise `Ticked`. |

36. A stopped agent's tick changes nothing, raises nothing and returns its stop reason with no task.
    Otherwise the tick count increases and becomes the context's tick index.
37. A blackboard change raises `BlackboardChanged` with a snapshot. Every write counts, even of an
    equal value.
38. Pending requests come from `SetRootTasks` (`RootTasksChanged`), `RequestReplan` and `Resume`
    (`Requested`) and a `Failure` in the previous tick (`ActionFailed`); the most recent wins. A
    complete plan triggers `NoPlan` when it has no task and `PlanCompleted` otherwise.
39. Validation is due when the blackboard changed, when an action ended in the previous tick, or on
    every tick when `ValidateOnlyWhenChanged` is false. An `InfeasibleTask` or `UnjustifiedMethod`
    violation replans in the same tick. Skipping validation on the other ticks finds the same
    violations, since opening a method only removes checks.
40. Replanning aborts the running action, plans the roots from the blackboard and adopts the
    result, or the empty plan when it has no task. `PlanChanged` carries the discarded plan with its
    cursor as it was cut (after a failure, the failed plan with the cursor at the failed task), the
    new plan, the trigger, the violation and the roots left unplanned. An empty plan is no plan,
    even when every root planned to a method without subtasks.
41. Executing rents an instance by the primitive's action ID when none runs. `Running` marks the
    current task started. `Success` applies only the primitive's `PlanAndExecute` effect sets to the
    blackboard, returns the instance and advances the plan. `Failure` returns the instance and replans on the next tick:
    in `Full` mode the plan is emptied, in `Partial` mode it is kept for the repair (replanning.md).
42. `Failure` increments the consecutive-failure counter; `Running` and `Success` reset it; ticks
    that execute nothing leave it. Reaching `StallLimit` (5 by default) stops with `Stalled` after
    the tick's result is built.
43. Aborting calls `OnAbort` on a running execution and reports its primitive as `AbortedTask`; an
    execution not started or already ended is dropped without calling the action.
44. Stopping raises `Stopped` once, after `Ticked` of the same tick, and leaves the plan empty. `SetRootTasks`, `RequestReplan` and
    `Resume` clear a stop; none aborts immediately, the next tick does.
45. Results: `RemainingPlan` is the pending tasks after the tick, `PlannedTasks` the new plan's tasks
    when it replanned, and `Message` is `No valid plan.`, `Goal reached.` or
    `Stalled after <n> failing ticks.` on a stop.
46. Exceptions from actions, effects, conditions or the planner leave `Tick` unchanged; the agent
    keeps the state it had at the throw point.
47. Disposing aborts the running action, empties the plan and makes later calls fail; disposing twice
    does nothing.
48. Construction copies the roots and checks that every primitive reachable from them has a
    registered action; `SetRootTasks` checks the same. A planner belongs to one agent.
49. Same domain, roots, options, seeds, blackboard writes and action statuses give the same results.
    A tick that neither replans nor sees a change allocates only its result.
50. Worked example (conformance case 3): tick 1 plans `[take_detour, cross_detour]` (`NoPlan`) and
    `take_detour` runs. The harness sets `route_is_dangerous` false. Tick 2 sees the change,
    validation reports `UnjustifiedMethod` on `reach_exit.safe_route`, the agent aborts
    `take_detour`, replans `[walk_direct]` (`UnjustifiedMethod`) and executes `walk_direct`.

### Shared facts

51. Raising a fact invokes the channel's event synchronously, in subscription order, over the
    handlers subscribed at the call.
52. A listening agent writes the fact into its blackboard unless its accepted keys exclude the key
    (ordinal), or the blackboard already holds an equal value; an unchanged value is not rewritten
    and triggers no validation.
53. The write changes the blackboard version, so the agent validates on its next tick. Raising a
    fact never plans or ticks an agent.
54. Listening returns a handle that unsubscribes when disposed; disposing the agent disposes every
    handle it holds. An agent may listen to several channels.
55. A channel belongs to one world: the plugin never creates a static or default channel. Facts arrive
    on the raising thread, which must be the thread that ticks the world's agents.

### Planning queue

56. Without a queue, the agent plans immediately (rule 40).
57. With a queue, a tick that would replan aborts the running action, empties the plan (keeping the
    cut plan, trigger and violation for the later `PlanChanged`), enqueues the agent unless it is
    already queued and returns `WaitingForPlanning`. A queued agent keeps its position; a newer
    trigger replaces the stored one.
58. While queued, a tick only observes the blackboard and checks the goal; reaching the goal leaves
    the queue and stops the agent. It validates and executes nothing.
59. `ProcessFrame` serves waiting agents first in, first out, skipping without counting agents
    stopped or disposed since they enqueued. Each served agent is planned from its blackboard as it
    is now; the result and the blackboard version are stored in the agent.
60. It stops after the plan budget, or when a time budget is set and reached (checked after each
    plan). It always builds at least one plan when an agent waits, then raises `FrameProcessed`.
61. On its next tick an agent adopts its stored result. When the blackboard changed since planning,
    the stored plan is validated first; a violation discards it and requeues the agent at the back
    with that violation's trigger. Adoption raises `PlanChanged`, then stops with `NoPlan` for an
    empty plan or executes the first task in the same tick.
62. `SetRootTasks`, `RequestReplan` and `Resume` discard a stored result; the next tick requeues the
    agent at the back. Disposing an agent removes it from its queue.
63. `ProcessFrame` runs once per frame before the world's agents tick; without it queued agents
    wait forever. A queue belongs to one world. Enqueue and dequeue are O(1).
64. Worked example: 30 agents listen to `alarm_raised`; it is raised; on the next frame all 30 find
    an `UnjustifiedMethod` and enqueue. With 4 plans per frame, the following frames build 4, 4, 4,
    4, 4, 4, 4 and 2 plans (26, 22, 18, 14, 10, 6, 2 and 0 deferred), and the agents adopt their
    plans in the order they enqueued.

## Errors

- Advancing or starting a complete plan: `The plan has no current task.`
- A record spanning beyond the tasks: `Decomposition of method '<id>' spans [<start>,<end>) outside
  a plan of <count> tasks.`; missing lists or elements are programming errors.
- Validating a record spanning beyond the remaining tasks: `Decomposition of method '<id>' spans
  [<start>,<end>) outside a remaining plan of <count> tasks.`
- Malformed action ID: `Action id '<id>' must match <pattern>.`
- Registering an unusable class: `Type <name> must derive from HtnAction, carry [HtnAction] and have
  a public parameterless constructor.`
- Duplicate action ID: `Action id '<id>' is already registered.`
- Creating or renting an unknown ID: `No action is registered with id '<id>'.`
- Ticking an ended execution: `Action '<actionId>' of task '<taskId>' has already ended.`
- Undefined status: `Action '<actionId>' returned undefined status <value>.`
- Missing service: `Service <name> is not available to agent '<agentId>'.`
- A negative pool capacity and null arguments are programming errors.
- Reachable primitives without a registered action: `Primitive tasks [<taskIds>] have no action or
  use action ids that are not registered: [<actionIds>].` (a missing ID prints as `none`).
- A planner already owned: `Planner is already owned by agent '<agentId>'.`
- `stallLimit` below 1 is a programming error; calls after `Dispose` throw `ObjectDisposedException`.
- A plan budget below 1 or a negative or NaN time budget is a programming error, as is a fact without
  a key.
- A planner exception inside `ProcessFrame` propagates; the agent being planned is left unqueued with
  no stored result and requeues itself on its next tick.

## Divergences

- [D-C13-1](divergences.md): the plan holds primitive tasks only.
- [D-C13-2](divergences.md): advancing or starting a finished plan fails.
- [D-C14-1](divergences.md): violations report each failed condition, not only keys.
- [D-C14-2](divergences.md): an infeasible-task violation names the primitive.
- [D-C14-3](divergences.md): validation applies effects to one simulated copy.
- [D-C15-1](divergences.md): actions have start, end and abort hooks around the tick.
- [D-C15-2](divergences.md): a primitive names its action by ID, resolved per agent.
- [D-C15-3](divergences.md): actions receive an agent context instead of the world.
- [D-C16-1](divergences.md): the agent stops itself on a goal, no plan or a stall.
- [D-C16-2](divergences.md): validation runs when something changed, not every tick.
- [D-C16-3](divergences.md): `PlanAndExecute` effects write the blackboard on success.
- [D-C16-4](divergences.md): the running action is aborted before every replan.
- [D-C16-5](divergences.md): requested replans and root changes.
- [D-C16-6](divergences.md): the tick that finds no plan raises `Ticked`.
- [D-C16-7](divergences.md): the blackboard is passed to each planning call.
- [D-C17-1](divergences.md): replans may wait in a planning queue.
- [D-C17-2](divergences.md): a shared-fact channel and agent subscription.
- [D-C17-3](divergences.md): a fact whose value is already present is not rewritten.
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
- `HtnAction` (`OnStart`, `Tick`, `OnEnd`, `OnAbort`), `HtnActionAttribute`, `TaskStatus`,
  `DelegateAction`, `ActionRegistry` (`IdPattern`, `Register`, `RegisterAll`, `RegisterDelegate`,
  `RegisterInline`, `Contains`, `Create`, `ActionIds`; it is the `IActionIdCatalog` of domain
  validation), `ActionInstancePool` (`Rent`, `Return`), `ActionExecution` (`State`, `LastStatus`,
  `Tick`, `Abort`) and `AgentContext` (`AgentId`, `Blackboard`, `Random`, `TickIndex`,
  `DeltaTime`, `SetService`, `TryGet`, `Get`). The Unity layer passes `GetComponent` as the service
  fallback and discovers action classes with `TypeCache` (#26).
- `HtnAgent(planner, actions, context, rootTasks, options)` with `Tick()`, `SetRootTasks`,
  `RequestReplan`, `Resume`, `Dispose`, the events `Ticked`, `PlanChanged`, `Stopped` and
  `BlackboardChanged`, and `Plan`, `CurrentExecution`, `TickCount`, `IsStopped`, `StopReason`.
  `HtnAgentOptions` (`Goal`, `StallLimit`, `ValidateOnlyWhenChanged`), `AgentTickResult`,
  `PlanChange`, `ReplanTrigger` and `AgentStopReason`. An internal constructor takes the validation
  function so tests can count validations. The MonoBehaviour that drives ticks comes with #26.
- `SharedFact`, `SharedFactChannel` (`FactRaised`, `Raise`), `HtnAgent.ListenTo(channel, keys)` and
  `IsWaitingForPlanning`, `PlanningQueue(maxPlansPerFrame, maxMillisecondsPerFrame, clock)` with
  `PendingCount`, `IsQueued`, `ProcessFrame` and `FrameProcessed` (`PlanningQueueFrame`), the option
  `HtnAgentOptions.PlanningQueue` and `AgentTickResult.WaitingForPlanning`. The Unity component that
  owns a world's channel and queue and calls `ProcessFrame` comes with #26.

### Native

The native core (`native/core/include/htn/execution.hpp`, namespace `htn`, [native](native.md)) holds
the executable plan and the plan validation of #19 and #20 (#66): every rule of "Executable plan" and
"Plan validation" above, with the C# messages; nothing in them is new behavior, so no divergence is
added (D-C13-1, D-C13-2 and D-C14-1 to D-C14-3 apply as in the C# core).

- **Executable plan.** `htn::ExecutablePlan` is an immutable value: a shared pointer to the tasks
  (primitive indices), the records (`htn::Decomposition`, absolute spans) and their candidate pool,
  plus the cursor and the started flag. Copying, `advance` and `start_current` add a reference and
  allocate nothing; `shares_data` tells whether two plans share their arrays. `make(domain, tasks,
  records, candidates, ...)` (or from self-contained `htn::MethodDecomposition`s) checks the indices
  against the domain and the record ranges with the C# `MethodDecomposition` messages, then a record
  ending beyond the tasks is `Status::Argument` (`ArgumentKind::Decompositions`) with `Decomposition of
  method '<id>' spans [<start>,<end>) outside a plan of <count> tasks.`; `from_planner(planner, ...)` is
  C# `FromResult`. The default value is the empty plan (no domain, complete, `current()` -1).
  `advance` and `start_current` on a complete plan are `Status::InvalidOperation` with `The plan has no
  current task.` `remaining_records(out)` writes `htn::RemainingDecomposition`s (method, compound,
  rebased span, depth, opened flag and the index of the source record, whose candidates the plan
  keeps) into a reused buffer; `is_opened(start, end)` is rule 6.
- **Validation.** `htn::PlanValidator` holds nothing, so one validator serves every agent and thread;
  `validate(domain, remaining_tasks, remaining_records, state, context, out, error)` and
  `validate(plan, state, context, out, error)` write into an `htn::PlanValidation`, the single-owner
  result that also holds the buffers the walk reuses: the simulated state (one `assign` of the input
  per call), the remaining records, the opening order (a stable bottom-up merge sort by start, then
  depth, rules 2 and 13), the checked constraint list and the report. Its `violation()` is an
  `htn::PlanViolation` (kind, position, replan target compound or -1, method or -1, primitive or -1),
  `failed_conditions()` the `htn::Unsatisfied` entries of the checked list (`find_unsatisfied`, then
  `find_unsatisfied_keys` gives `failed_condition_keys()`, as the C# validator calls them), and
  `state_before_violation()` the simulated state itself: the walk stops at the first violation, so it
  already is the snapshot of rule 16, and nothing writes it until the next validation into the same
  result (adapters copy it). A record ending beyond the remaining tasks is `ArgumentKind::
  RemainingDecompositions` with `... outside a remaining plan of <count> tasks.`; condition, effect
  and free-logic errors propagate with the primitive or method in `error.element`, and leave the
  result valid. `context` reaches every free-logic callback.
- **Allocation.** Validating into a warm `htn::PlanValidation` allocates nothing, whatever the outcome
  (`Validate_WarmedUp_DoesNotAllocate`, `Capi_ValidatePlan_WarmedUp_DoesNotAllocate`), and neither do
  `advance`, `start_current` and `remaining_records` into a warm buffer
  (`Advance_WarmedUp_DoesNotAllocate`); `make` allocates the shared arrays once.
- **C ABI 7.** `htn_executable_plan_*` and `htn_validation_*`, `htn_validate_plan` and
  `htn_validate_remaining` ([native](native.md) rule 21c).
- **Tests.** `native/tests/executable_plan_tests.cpp` and `plan_validator_tests.cpp` have every case of
  the C# `ExecutablePlanTests` and `PlanValidatorTests` with their C# names (`Throws<X>Exception` read
  as the status; the free-standing C# tasks and records are declared in a test domain by
  `execution_support.hpp`), the case 7 walk-through at every cursor state, the five worked examples
  of rule 20 through executable plans, and the sharing, domain and allocation cases;
  `capi_execution_tests.cpp` the ABI.
- **Unity adapter.** `HtnGraph.Native` wraps them ([native](native.md) rule 25c):
  `NativeExecutablePlan` (the C# `ExecutablePlan` API on native indices, `IDisposable`; `Advance` and
  `StartCurrent` return new plans sharing the native arrays), `NativePlanValidator` with
  `NativePlanValidation` and `NativePlanViolation` (native indices, the violation's state as a C# core
  `WorldState`), and `NativeCorePlanValidator`, the C# `PlanValidator` API (`Validate(remainingTasks,
  remainingDecompositions, state)`, `Validate(plan, state)` returning the C# `PlanValidation`) over a
  C# domain mirrored into the native core, with `ToNative(ExecutablePlan)`.
  `ValidationParityTests` (`HtnGraph.Tests.Native`) runs the #19 walk-throughs (cases 7 and 10 and a
  planned key-door plan at every cursor state, the empty plan and the errors), every
  `PlanValidatorTests` scenario, the five worked examples at every cursor state of their plans, and
  60 seeded random domains (plans at random cursor positions after random world changes, values of
  the other kind and unknown keys included, and random remaining parts with any span, depth and
  opened flag) through both cores and compares the full text of remaining parts, outcomes and
  exceptions; `ValidationFixtureParityTests` (conformance assembly) validates, through both
  validators, every plan and blackboard the agent validates while running each of the 15 conformance
  fixtures that assert `INFEASIBLE_TASK` or `UNJUSTIFIED_METHOD`. The agent (`HtnAgent`,
  `HtnAgentBehaviour`) still validates with the C# core until #68.

### Native agent

The native core (`native/core/include/htn/agent.hpp`, [native](native.md) rule 17d) runs the agent of
"Actions", "Agent tick", "Shared facts" and "Planning queue" above, and the authority of
[networking](networking.md), with immediate full replanning: the C# `HtnAgent` with `ReplanMode.Full` and
`ImmediateReplanPolicy` (#68). Partial replanning and the replan policies stay in the C# core until #74,
so the tick results carry no `Replan` record and no `PolicyOutcome`. Nothing here is new behavior: the
divergences of #21 to #24 apply as in the C# core.

1. **Construction.** `htn::Agent::create(id, planner, actions, blackboard, roots, options, context, ...)`
   copies the roots and walks every compound and primitive reachable from them in the C# order (a stack
   of the roots in order, then each compound's methods' subtasks in port order), collecting the
   primitives whose action ID is unbound or not in the `htn::ActionRegistry`; any is
   `Status::InvalidOperation` with `Primitive tasks [<ids>] have no action or use action ids that are not
   registered: [<action ids>].` (an unbound action prints `none`). A stall limit below 1 is
   `Status::Argument` (`ArgumentKind::StallLimit`, `Stall limit must be at least 1, got <value>.`). A root
   with index -1 (a task of an unknown type) is skipped there and fails the first plan. The agent resolves
   each reachable primitive's action index once, so ticks never look an ID up.
2. **Tick order.** `tick` follows rules 6 to 13 of "Agent tick" step for step with the C# agent's fields
   (pending request, failed plan, cut plan, queued trigger and violation, stored plan and version, standing
   violation): count, authority (the callback, or the value written with `set_authority`), observe (the
   blackboard's version plus the external changes the adapter noted; the snapshot event only with
   subscribers, into a reused state), goal, stored plan or queue or decide (pending request, plan complete,
   validation when due), enqueue or replan, execute one step, stall, report. A stopped agent returns its
   stop reason and message (`Stalled after 0 failing ticks.` once stalled, as the C# agent words it)
   without counting or raising anything.
3. **Actions.** The core drives each execution as C# `ActionExecution` and `ActionInstancePool` are
   driven, through the action's callback: Rent before the first tick of an execution, Start once, Tick
   (Running, Success or Failure; another value is `Status::InvalidOperation`, `Action '<id>' returned
   undefined status <n>.`), End with the terminal status, Abort when a running execution is interrupted
   (an execution that never started is dropped without a call), and Return after End or Abort. On Success
   the primitive's `PlanAndExecute` effect sets are applied to the blackboard, then the plan advances; on
   Failure the plan is kept as the failed plan and `ActionFailed` is requested for the next tick. The
   engine keeps the pool; the call context names the agent.
4. **Errors.** A planner, validation, goal, effect or free-logic error, a negative callback result
   (`Status::Callback`, the value in `ErrorInfo::a`) and a handler that called `abort_tick` return from
   `tick` at the step where the C# agent's exception would leave it, with the same fields set, so the next
   tick continues as the C# agent does. `tick` from inside the agent's own tick is `Status::Reentrant`;
   any call after `dispose` is `Status::InvalidOperation`.
5. **Violations.** The agent validates into one of three `htn::PlanValidation` buffers, never into the one
   holding the standing or the queued violation, so a violation reported ticks after it was found (a
   queued replan adopted later) is still intact. Tick results and plan changes point at the buffer; they
   are valid until the next tick.
6. **Shared facts.** `listen_to(channel, keys)` writes a fact unless the filter excludes its key, the
   domain does not know its key, or the blackboard already holds a strictly equal value (a String compared
   by text); a String value travels as text and is interned into each listening blackboard. Raising never
   plans or ticks. A native blackboard holds only the keys its domain interned, so an adapter whose engine
   blackboard holds other keys handles those facts on its side and reports the writes with
   `note_external_change`.
7. **Planning queue.** `htn::PlanningQueue::make(max_plans, max_milliseconds, clock)` checks the budget
   (`Max plans per frame must be at least 1, got <value>.`, `Max milliseconds per frame must be finite and
   non-negative, got <value>.`); `process_frame` dequeues in FIFO order (tickets, so a removed and re-added
   agent goes to the back), drops agents stopped, disposed or without authority, plans each from its
   current blackboard with its own call context, stops after the plan count or once the clock (100 ns
   ticks) passed the time budget, and raises `frame_processed`; a planning error names the agent
   (`failed_agent`) and restores its queued trigger as a pending request, as the C# queue does. A queue
   destroyed before its agents detaches them.
8. **Allocation.** A tick that neither replans nor changes anything allocates nothing after warm-up:
   plans are shared values, the result is a member, the snapshot state and validation buffers are
   reused.
9. **C ABI 8.** `htn_actions_*`, `htn_agent_*`, `htn_channel_*` and `htn_queue_*` ([native](native.md)
   rule 21d).

### Unreal

Over the native core ([unreal](unreal.md), "Native core adapter"); public headers in
`HtnGraphCore/Public/Execution/` include no core header. `FHtnExecutablePlan`, `EHtnPlanViolationKind`,
`FHtnPlanViolation`, `FHtnPlanValidation` and `FHtnPlanValidator` follow the API of #66 adapted to
native types as in #64 and #65: tasks are primitive indices (`TConstArrayView<int32>`), records
`FHtnMethodDecomposition`, and the violation's target, method and task are indices (`INDEX_NONE` for
none).

1. **Sharing.** `FHtnExecutablePlan` holds its domain (`TSharedPtr<const FHtnNativeDomain>`) and a
   shared cursor state with the core plan (whose tasks, records and candidates every copy shares) and
   the engine records (`TSharedPtr<const TArray<FHtnMethodDecomposition>>`). `Advance` and
   `StartCurrent` allocate one small cursor state and never copy the arrays: `GetTasks` and
   `GetRemainingTasks` are views into the core plan's task array, valid while any copy of the plan
   lives (`Advance_LargePlan_SharesTaskArray` compares the data pointers). `GetRemainingDecompositions`
   builds a new array (rebasing creates values). `FromResult` moves the result's records.
2. **Domain lifetime.** A non-empty plan keeps its domain alive through `GetDomain()`; indices in it
   stay valid as long as the plan (`GetDomain_NonEmptyPlan_KeepsDomainAlive`).
3. **Violation payload.** `FHtnPlanViolation` is created once per violation and shared through
   `TSharedPtr<const FHtnPlanViolation>` by validations (tick results and debug data later); its
   `StateBeforeViolation` is an independent copy (`TSharedRef<const FHtnNativeWorldState>`) of the core
   result's state. Its constructor checks the kind's element (`checkf`).
4. **Errors.** A record beyond the tasks is a data error (`InvalidArgument` with the core's message,
   `Make` and `Validate`); misuse of a complete plan is `checkf` (`The plan has no current task.`), as
   is validating a plan against a state of another domain. Condition, effect and free-logic errors
   propagate as `THtnResult` errors.
5. **Allocation.** The validator is stateless, so each call makes its own core result (one state copy)
   and, for a violation, one shared violation with its state copy; the opening order is the core's
   merge sort over reused buffers, not `Algo::StableSort`. Engines that need a validation without
   allocation use the core's `htn::PlanValidation` directly (the C ABI and the Unity adapter do).
6. **Threading.** Plans are immutable and readable from any thread; the validator holds nothing and
   may serve every agent.

Specs (`HtnGraphTests/Private/Core/Execution/`): `HtnGraph.Core.ExecutablePlan` and
`HtnGraph.Core.PlanValidator` mirror the C# test classes of #19 and #20 (`Constructor_` read as `Make_`,
`Throws<X>Exception` as `Returns<Kind>Error`, `Validate_EffectThrows_PropagatesException` as
`Validate_EffectFails_ReturnsWorldValueError`, `FromResult_CopiesTasksAndRecords` as
`FromResult_MovesTasksAndRecords`; the two complete-plan cases are `checkf`, so not applicable), with
the Unreal-specific cases (`Advance_LargePlan_SharesTaskArray`, `GetDomain_NonEmptyPlan_KeepsDomainAlive`,
`DefaultConstructed_IsComplete`, `Validate_Violation_IsSharedBetweenCopies`), the case 7 walk-through
at every cursor state, the five worked examples on planned plans and the snapshot-equals-input case;
`HtnTestPlans.h`/`.cpp` declare the free-standing tasks and records in a domain and plan the case 3, 4,
6, 7 and 10 scenarios with `FHtnNativeDomainBuilder` and `FHtnPlanner`.
