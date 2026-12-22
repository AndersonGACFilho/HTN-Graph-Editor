# Execution

## Scope

How an agent holds and runs a plan: the executable plan with its cursor and opened methods (#19).
Plan validation (#20), actions (#21), the agent tick loop (#22), shared facts and the planning queue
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

## Errors

- Advancing or starting a complete plan: `The plan has no current task.`
- A record spanning beyond the tasks: `Decomposition of method '<id>' spans [<start>,<end>) outside
  a plan of <count> tasks.`; missing lists or elements are programming errors.

## Divergences

- [D-C13-1](divergences.md): the plan holds primitive tasks only.
- [D-C13-2](divergences.md): advancing or starting a finished plan fails.

## Engine notes

### Unity

- `HtnGraph.Execution.ExecutablePlan` with `Empty`, `FromResult`, `Tasks`, `Decompositions`,
  `ExecutedCount`, `CurrentStarted`, `IsComplete`, `Current`, `RemainingTasks`,
  `RemainingDecompositions`, `Advance()`, `StartCurrent()` and `IsOpened(record)`. A complete plan
  throws `InvalidOperationException`; a bad span throws `ArgumentOutOfRangeException`.
