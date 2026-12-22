# Execution

## Scope

How an agent holds and runs a plan: the executable plan with its cursor and opened methods (#19),
the two-level validation of the remaining plan (#20), the actions that run primitive tasks (#21),
the agent tick loop (#22), and shared facts with the planning queue (#23). Authority (#24),
partial replanning (#35) and the replan policy (#36) extend this file.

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
