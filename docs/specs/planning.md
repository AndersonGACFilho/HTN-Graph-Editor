# Planning

## Scope

How the planner orders and explores methods: the method selection strategy contract and its base
implementations (#15), and the planner that turns root tasks into a plan with method-level
backtracking and decomposition records (#16), the declared heuristic strategy (#17), and the
planner's events and planning cost (#18), the cost-ordered heuristic (#33) and the optimal search
by branch and bound (#34). The strategy contract and the three base strategies also exist in the
native core with their Unity and Unreal adapters (#64), and so do the planner, its decomposition
records, events, trace and planning cost (#65, engine notes below), except the cost-ordered strategy
and branch and bound (#73).

## Concepts

- **Method selection strategy**: the extension point that orders the feasible methods of a compound
  before the planner explores them. Backtracking still visits every feasible method; the strategy
  changes only the order. User code, the declared heuristic and the private learning module plug in
  here, with no change to the planner.
- **Feasible methods**: the methods of a compound whose preconditions and invariants all hold, in
  declaration (port) order.
- **Plan**: a flat list of primitive tasks in execution order plus one decomposition record per
  applied method.
- **Decomposition record**: which method decomposed which compound, over which half-open span
  `[start, end)` of the plan, at which depth, with the candidates the strategy offered and the ones
  that failed before it.

## Behavior

### Method selection strategies

1. The planner asks the strategy once per compound expansion, after filtering the feasible methods
   and before decomposing any of them, even when there are none or only one.
2. A strategy returns a permutation of the feasible methods: the same methods, each exactly once,
   nothing added or removed. The planner checks this (#16).
3. A strategy never changes the list it receives nor writes the state (it gets a read-only view); it
   may create a new list for its result.
4. **Depth-first** returns the list it received, unchanged and uncopied: feasible
   `[a.first, a.second, a.third]` gives `[a.first, a.second, a.third]`. It is the default.
5. Depth-first is stateless and may be shared by any number of agents and planners; it has no fields,
   so a Unity inspector can hold it (#26).
6. **Random**:
   1. draws one uniform number in `[0, 1)` per feasible method, in declaration order;
   2. returns a new list sorted by that number ascending with a stable sort, so equal numbers keep
      declaration order;
   3. draws nothing for an empty list and exactly one number for a single method, so the generator
      advances by exactly the number of feasible methods per call, as in the spec;
   4. ignores the compound, the depth and the state.
7. Two random strategies built with the same seed and fed the same calls return the same orders.
   The seed is chosen per agent (#22, #26), and a random strategy is never shared between agents:
   one agent's draws would change the other's orders.
8. A random strategy given an existing generator keeps it; drawing from that generator elsewhere
   breaks reproducibility.
9. Neither strategy logs nor keeps references to the methods after returning.
10. Both strategies are O(n log n) or better and create at most one list per call (none for
    depth-first).

### Planning call

11. Planning copies the given state once into a private simulated state; every effect of the call
    applies to that copy, and the given state is never written. No other copy is made.
12. Root tasks are planned in order, each at depth 0, extending the same plan, records and simulated
    state. A root may be a compound or a primitive.
13. When a root cannot be planned, planning stops: that root and every later one are reported as
    unplanned, later roots are not attempted, and the result holds the prefix planned so far. Roots
    `[r1, r2, r3]` with `r2` failing give the plan of `r1`, planned `[r1]` and unplanned `[r2, r3]`.
14. "Has plan" means the plan holds at least one primitive. Roots that all planned to empty methods
    give no plan and no unplanned root; the caller decides what that means (#22 keeps the spec's
    reading: no plan). No roots give an empty result.
15. A primitive is planned when its preconditions hold in the simulated state (a missing key fails
    its condition); every effect set then applies in order, plan-only and plan-and-execute alike,
    and the primitive is appended. When a precondition fails, nothing is written.

### Backtracking and trials

16. The feasible methods of a compound are collected into a new list for every expansion (records
    keep the strategy's result, so a shared buffer would be overwritten by nested expansions).
17. The strategy is asked exactly once per expansion, also with no feasible method, and its result
    must be a permutation of the feasible methods; anything else fails the call (D-C10-2).
18. For each method of the ordered list, in order: remember the plan length and the record count,
    open a trial on the simulated state, and plan each subtask in order at the next depth, stopping
    at the first failure. If every subtask planned, commit the trial, append the record and succeed.
    Otherwise close the trial uncommitted, which rolls back every write since it opened, those of
    committed nested trials included; truncate the plan and the records to the remembered lengths, so
    the abandoned branch leaves nothing; and try the next method.
19. When every ordered method fails, or none is feasible, the compound fails.
20. A method without subtasks succeeds at once with an empty span, which stays in the result.

### Decomposition records

21. A record is appended when its method succeeds, so a nested method's record precedes its
    parent's (post-order). In the key-door domain of conformance case 1 the plan is
    `[go_to_key, pickup_key, go_to_door, open_door, go_to_goal]` and the records, in order, are
    `ensure_has_key.acquire_key [0,2) depth 1`, `ensure_door_open.open_door [2,4) depth 1`,
    `escape.prepare_and_exit [0,5) depth 0`.
22. The candidates are the whole ordered list the strategy returned; the failed methods are the
    prefix of the candidates before the chosen method (ordered `[gather.water, gather.berries, …]`,
    water failing and berries succeeding, gives failed `[gather.water]`).
23. A record's span covers every primitive its method produced, nested methods included.
24. Records refer to the domain's methods and compounds, never copies. The opened flag is false in
    planner output; the executable plan sets it (#19).

### Limits

25. A compound at a depth equal to or above the depth limit is not expanded: it fails at once,
    without collecting methods or asking the strategy. With the default limit 64, depths 0 to 63
    expand; a compound `loop` whose only method is `[step, loop]` fails with limit 8 after expanding
    depths 0 to 7, without overflowing the stack (D-C10-1). The limit lies in `[1, 1024]`.
26. A root of an unsupported task type fails the call (D-C5-5). Errors raised by conditions or
    effects propagate unchanged; every open trial is closed on the way out, so the given state is
    untouched.
27. Planning is not reentrant: asking the same planner to plan from inside its strategy fails.
    Different planners may plan concurrently over the same domain.
28. The same domain, roots, state and strategy state give equal results. The planner keeps no state
    between calls besides its domain, strategy and limits (D-C10-4); the result always describes the
    planned prefix and the unplanned roots (D-C10-3).
29. One state copy per call and one trial per method attempt; the recursion depth is bounded by the
    depth limit, so the largest limit cannot overflow the stack. The limit does not bound breadth:
    several recursive methods per level can still take exponential time (budgets arrive with #34).

### Declared heuristic strategy

30. The designer declares a score per method ID, constant or computed from the simulated state; the
    strategy tries the lowest score first and holds no domain knowledge of its own, so one
    implementation serves every domain. The scores are copied when the strategy is created.
31. Each feasible method's score is evaluated once per call, in declaration order: its declared
    score with the simulated state, or 0 when it has none.
32. The result is a new list sorted by score ascending with a stable sort, so equal scores keep
    declaration order. Example (conformance case 9): methods `[gather.water, gather.berries,
    gather.wood, gather.stone]` with berries = 1, wood = the value of `forest_distance` (2) and
    stone = 1, water undeclared, give `[gather.water (0), gather.berries (1), gather.stone (1),
    gather.wood (2)]`.
33. Negative scores and infinities are valid and sort numerically; a NaN score fails the call
    (D-C11-1).
34. The compound and the depth are ignored; the state only reaches the score functions, which must
    not write it. The strategy has no mutable state and may be shared when its scores are pure.
35. Helpers: a constant score, and a score that reads a numeric key (an Int converts to a double);
    reading an absent or non-numeric key fails. Scored IDs that name no method of a domain can be
    listed, for tools to warn about (D-C11-2).
36. One score call per method and no allocation besides the result and one score buffer per call.
    The score does not change with the agent's preferences; preference-aware ordering comes with
    #33 and the learning module, through the same strategy interface.

### Planning events

37. Debugger, profiler and log never query the planner; they subscribe to its events (events.md).
    Every planning call that returns raises, after the search, first "plan built" with the cost of
    the call and then "plan decided" with the records of the returned plan, once each, also without
    a plan. A call that fails raises neither; trace entries already raised stay raised.
38. "Plan decided" carries the records of the planned prefix in post-order; records of abandoned
    branches and unplanned roots never appear, and a failing first root gives an empty list (D-C12-3).
39. The planning trace is raised synchronously in search order (D-C12-1): root started (before each
    root); compound expanded (after the strategy returned, with the feasible methods, the offered
    order and, for each infeasible method in declaration order, its failed preconditions then failed
    invariants); method failed (after the rollback); method applied (with its span); primitive
    planned (with its plan index); primitive rejected (with its failed preconditions); depth limit
    reached; and root unplanned (for the first failing root only).
40. The subscriptions are read at the start of each call: without a "plan built" subscriber no ID
    lists or stats are built, without a trace subscriber no entries are created and no failed
    conditions computed, without a "plan decided" subscriber nothing is raised. A subscriber added
    during a call takes effect on the next call.

### Planning cost

41. The counters match the spec: the feasible method IDs of every expansion in declaration order
    (pre-order, abandoned branches included); the tried method IDs in attempt order; backtracks
    (failed attempts); and the deepest expanded compound (also one with no feasible method; compounds
    stopped by the depth limit change no counter). The duration runs from the start of the call to
    just before "plan built" is raised.
42. Conformance case 9: feasible `[gather.water, gather.berries, gather.wood, gather.stone]`, tried
    `[gather.water, gather.berries]`, 1 backtrack, depth 0. Case 1: feasible and tried
    `[escape.prepare_and_exit, ensure_has_key.acquire_key, ensure_door_open.open_door]`, 0 backtracks,
    depth 1.
43. A cost recorder sums the calls it hears: plans built, total duration, feasible and tried counts,
    backtracks, the maximum depth, and decisions (kept records with more than one candidate; a
    compound with a single feasible method is not a decision, conformance case 8). Replans are the
    plans after the first. It may listen to several planners; detaching stops both subscriptions.
44. The summary line follows the spec, with singular nouns for counts of exactly 1, in the invariant
    culture: `Planning: 1 plan (0 replans), 2 of 3 feasible methods tried, 0 backtracks, depth 0,
    1 decision, 0.05 ms`.

### Cost-ordered strategy

45. The strategy copies the simulated state once per call into a scratch state and never writes the
    received state. It reads the agent's current weights once per call and uses them for every
    comparison of that call.
46. Each feasible method is estimated inside a trial on the scratch state, walking its subtasks in
    port order from cost zero. A primitive whose preconditions fail makes the estimate infeasible;
    otherwise its cost (cost.md) is added and its effects applied. A compound at nested depth `d`
    (the method's direct subtasks are at depth 1) beyond the lookahead depth, or met with the
    expansion budget spent, makes the estimate partial with the cost so far and stops the walk, since
    the state after an unexpanded compound is unknown. Otherwise its feasible methods are tried in
    port order, one expansion each, in nested trials; the first whose simulation is not infeasible is
    kept and its cost added, a partial nested result makes the whole estimate partial, and when none
    succeeds the estimate is infeasible. A method without subtasks is complete at zero.
47. Complete and partial estimates come first, sorted ascending with the agent's cost model; infeasible
    estimates come last. The sort is stable, so equal costs and infeasible methods keep port order. A
    partial cost is an optimistic prefix, a lower bound when steps are non-negative.
48. The strategy only orders: the result is a permutation of its input, the planner keeps
    backtracking in that order, and an infeasible estimate, limited by the lookahead, stays offered.
49. Worked example, objectives (time, risk): `reach_goal` offers `[short_route, safe_route]`, where
    `short_route` is `cross_hazard` (time +2, risk +3) and `safe_route` is `detour` (time +4, risk +1).
    Cautious weighted sum (0.2, 0.8) gives 2.8 and 1.6 and offers `[safe_route, short_route]`;
    aggressive (0.8, 0.2) gives 2.2 and 3.4 and offers `[short_route, safe_route]`.
50. Effect and objective errors propagate after every trial rolls back. The same inputs and weights
    give the same order.
51. The last estimates are kept in returned order for diagnostics; with a logger, one debug line per
    call: `Task <compound>: cost estimates [<methodId>=<kind>:<cost>, ...]`.
52. The strategy holds a scratch state and its last estimates, so one instance belongs to one agent.
    A call costs at most `feasible × maxExpansions` method attempts plus their primitive effects.

### Branch and bound

53. Without optimal search settings the planner is the first-found search above. With them, every
    call runs branch and bound with the same domain, strategy, depth limit, trials and feasibility
    checks.
54. The roots are planned as one sequence, and the search enumerates complete decompositions of the
    whole sequence depth-first: at each compound the strategy orders the feasible methods (the
    permutation check still applies) and each is tried in a trial; a primitive whose preconditions
    fail ends the branch; a primitive appended adds its predicted step cost (cost.md) to the branch
    cost.
55. A branch that completes every root is a candidate. It replaces the best plan only when the cost
    model ranks it strictly cheaper, so equal costs keep the earlier candidate and the result equals
    the first-found plan. The best plan is kept as copies of its tasks, records and cost, and the
    search backtracks to look for cheaper plans.
56. After a step, while pruning is enabled and a best plan exists, a branch that is not strictly
    cheaper is cut, counted as a prune and as a backtrack of its method attempt. Pruning stays enabled
    until the first step that is not safe (a gain, cost.md rule 21) and then stays off for the rest of
    the call. The weights are read once per call.
57. Each method attempt is one expansion. Before an attempt the search stops when the expansion
    budget is spent or the time budget elapsed. The plan is proved optimal only when a complete plan
    was found, the budget was not spent and pruning stayed on; with a gain anywhere in the explored
    space the result is the best plan of a budgeted exploration.
58. Without any complete candidate, the first-found search runs on the same roots and state and its
    result is returned, prefix and unplanned roots included, with "no complete plan" and its predicted
    cost in the report.
59. The returned tasks and records are the best plan's; its final state replays the plan's effects on
    a copy of the planning state; every root is planned.
60. A kept record lists as candidates the strategy's order at that expansion, and as failed every
    candidate offered before the chosen method: those were explored and failed, were pruned or led to
    a costlier plan (D-C29-2).
61. "Plan built" is raised once per call and covers the whole search, the fallback included: feasible
    IDs of every expansion, tried IDs in attempt order, attempts without a complete plan below them as
    backtracks, maximum depth and duration. "Plan decided" is raised once with the returned records.
    The search raises no trace entries.
62. Worked example: root `collect` offers `[long, short]`, objective time; `long` is `walk` (+3) twice
    and `short` is `dash` (+2). First-found returns `[walk, walk]`. Branch and bound finds `long` at 6,
    then `short` at 2, and returns `[dash]`, with the record `collect.short`, candidates
    `[long, short]`, failed `[long]`; proved optimal, two complete plans, no prune. With the port
    order reversed, the best plan `[dash]` costs 2, and in `long` the first `walk` reaches 3, which
    cuts the branch: one prune and one complete plan.
63. With an expansion budget only, results are identical across runs; a time budget makes the explored
    part machine-dependent. Effect and objective errors propagate after every trial rolls back.

## Errors

- A missing compound, method list, state or generator is a programming error.
- A strategy result that is not a permutation: `Strategy <type> returned an invalid order for task
  '<id>': expected a permutation of [<ids>], got [<ids>].`
- A depth limit outside its range: `MaxDepth must lie in [1, 1024], got <value>.`
- Planning from inside the same planner: `Planner.Plan is not reentrant.`
- A NaN score: `Score of method '<id>' is NaN.`; a missing score function:
  `Score of method '<id>' is null.`; a score key that is absent:
  `Score key '<key>' is missing from the world state.`; or not numeric:
  `Score key '<key>' holds <Kind>; expected Int or Float.`
- A root of an unsupported task type fails with the task-type error of domain.md.

- Optimal search settings: `Max expansions must be at least 1, got <value>.` and `Time budget must be
  positive, got <value>.`
- Lookahead limits: `maxDepth must be non-negative, got <value>.` and `maxExpansions must be at
  least 1, got <value>.`

## Divergences

- [D-C29-1](divergences.md): an optional optimal search by branch and bound.
- [D-C29-2](divergences.md): under branch and bound, failed lists every candidate offered before the
  chosen method.
- [D-C9-1](divergences.md): the strategy receives the decomposition depth.
- [D-C9-2](divergences.md): the random generator differs from the spec's.
- [D-C9-3](divergences.md): there is no unseeded random strategy.
- [D-C9-4](divergences.md): strategies do not log their order.
- [D-C10-1](divergences.md): a depth limit fails unbounded recursion.
- [D-C10-2](divergences.md): the strategy's result is checked to be a permutation.
- [D-C10-3](divergences.md): planning always returns a result with the unplanned roots.
- [D-C10-4](divergences.md): the planner keeps no state between calls.
- [D-C5-5](divergences.md): an unsupported task type, as a subtask or as a root, is rejected.
- [D-C11-1](divergences.md): a NaN score is rejected.
- [D-C11-2](divergences.md): score helpers and the unknown-ID check are plugin additions.
- [D-C11-3](divergences.md): the declared heuristic does not log its scores.
- [D-C12-1](divergences.md): the search is reported as trace events, not log lines.
- [D-C12-2](divergences.md): event names and the duration type.
- [D-C12-3](divergences.md): a failed plan announces the records of its planned prefix.

## Engine notes

### Unity

- Types live in `HtnGraph.Planning`: `IMethodSelectionStrategy.OrderMethods(task, feasibleMethods,
  depth, state)`, `DepthFirstStrategy` (`[Serializable]`) and `RandomStrategy(int seed)` or
  `RandomStrategy(System.Random)`. Null arguments throw `ArgumentNullException`.
- The random strategy draws with `System.Random.NextDouble()` and sorts with LINQ `OrderBy`, which is
  stable; `List<T>.Sort` is never used, because it is not. `UnityEngine.Random` is never used.
- `Planner(domain, strategy, options)` with `Plan(rootTasks, state)` returning `PlanningResult`
  (`Tasks`, `Decompositions`, `FinalState`, `PlannedRoots`, `UnplannedRoots`, `HasPlan`);
  `PlannerOptions` (`DefaultMaxDepth` 64, `MaxSupportedDepth` 1024); `MethodDecomposition`
  (`Rebased`, value `Equals`). A non-permutation throws `HtnGraph.MethodOrderingException`;
  reentrancy throws `InvalidOperationException`; an unsupported root throws
  `UnknownTaskTypeException`.
- `DeclaredHeuristicStrategy(IReadOnlyDictionary<string, MethodScore>)` with `UnscoredValue`,
  `ScoredMethodIds` and `FindUnknownMethodIds(domain)`; `MethodScore` is a delegate over
  `IReadOnlyWorldState`; `MethodScores.Constant` and `MethodScores.FromKey`. A NaN score throws
  `InvalidOperationException`; an absent key throws `KeyNotFoundException`; a non-numeric key throws
  `WorldValueException`.
- The planner's events are `HtnEvent<T>` properties: `PlanBuilt` (`PlanningStats`), `PlanDecided`
  (`IReadOnlyList<MethodDecomposition>`) and `TraceRecorded` (`PlanningTraceEntry` with
  `PlanningTraceKind` and `InfeasibleMethod`). `PlanningCostRecorder.Attach(planner)` returns a
  handle; `Snapshot()` returns a `PlanningCost`. The duration uses `Stopwatch.GetTimestamp`, which
  does not allocate.
- `CostOrderedStrategy(costModel, options, logger)` with `LastEstimates`, `MethodCostEstimator`,
  `MethodCostEstimate`, `MethodCostEstimateKind` and `CostLookaheadOptions` (defaults: depth 3,
  256 expansions).
- `PlannerOptions(maxDepth, optimalSearch)` with `OptimalSearchOptions(costModel, maxExpansions,
  timeBudget)` (default 10 000 expansions); `PlanningResult.OptimalSearch` is an
  `OptimalSearchReport` (`Cost`, `FoundCompletePlan`, `ProvedOptimal`, `BudgetExhausted`,
  `PruningDisabled`, `Expansions`, `CompletePlansFound`, `Prunes`), null in first-found mode.

### Native

The native core (`native/core/include/htn/strategies.hpp`, namespace `htn`, [native](native.md))
implements rules 1 to 10 and 30 to 36 (#64) and, with the planner of #65, every rule of "Planning
call", "Backtracking and trials", "Decomposition records", "Limits", "Planning events" and "Planning
cost" (below, "Native planner"); `htn_strategy_order` still calls a strategy directly.

- **Contract.** `htn::MethodSelectionStrategy::order_methods(domain, compound, feasible, depth,
  state, context, out, error)` writes the feasible method indices (in port order) in the order to
  try into `out`, a caller buffer with one entry per feasible method, and never writes `state`
  (a `const htn::WorldState&`). It returns `Status::Argument` when `compound` or a feasible entry is
  not an index of `domain`, `state` belongs to another domain or `out` has another size; otherwise the
  strategy's own outcome. `name()` is the name of the method-ordering message (`DepthFirstStrategy`,
  `RandomStrategy`, `DeclaredHeuristicStrategy`: the C# type names).
- **Depth-first.** `htn::DepthFirstStrategy` copies the input to `out`; it has no state, so one
  instance serves any number of planners and threads, and it allocates nothing
  (`OrderMethods_WarmedUp_DoesNotAllocate`). Rule 4's "same instance" reads "same order".
- **Generator.** `htn::SystemRandom` reproduces .NET's seeded `System.Random` exactly: the
  subtractive generator of Knuth that `new Random(seed)` uses in .NET Framework, Mono (Unity) and
  .NET (`Net5CompatSeedImpl`), seeded with a 56-entry table (a negative seed counts as its absolute
  value, `int.MinValue` as `int.MaxValue`), `NextDouble` = `InternalSample() * (1.0 / int.MaxValue)`,
  with C#'s wrapping `int` arithmetic (the seeding of large seeds overflows). For the same seed it
  returns the same doubles, bit for bit, as `System.Random.NextDouble` on .NET 10 (the values of
  `native/tests/system_random_tests.cpp`: seeds 0, 1, 7, 42, `int.MaxValue`, `int.MinValue` and
  the 10 000th draw) and on Unity's Mono (`StrategyParityTests`), so the native random strategy, the
  C# `RandomStrategy`, the Unity and Unreal adapters and Godot give the same orders for the same seed.
  `next_double()` is virtual, as `NextDouble` is, so tests script the draws. D-C9-2 (the spec draws
  from Python's generator) still applies.
- **Random.** `htn::RandomStrategy(seed)` owns its generator; `RandomStrategy(SystemRandom&)`
  borrows one (C# `RandomStrategy(System.Random)`). One draw per method in input order, then a
  stable bottom-up merge sort of the positions by draw (the right run wins only when strictly
  lower, so ties keep port order); no draw for an empty input. `last_draws()` keeps the draws of the
  last call in input order, for the debugger, and never affects ordering.
- **Declared heuristic.** `htn::DeclaredHeuristicStrategy::add(methodId, MethodScore)` copies a
  score per method ID (ordinal); `htn::MethodScore::constant(v)`, `MethodScore::from_key(key)` (an Int
  as a double, a Float as is) and `MethodScore::from_logic(std::shared_ptr<const ScoreLogic>)` (an
  engine function, called with the simulated state and the call context, returning 0 or a negative
  code). Each score is evaluated once in input order, the first failure stops the call (the method
  in `error.element`), a NaN score is `InvalidOperation`, the sort is the random strategy's.
  `scored_method_ids()` (declaration order), `find_unknown_method_ids(domain, out)` (ordinal order
  of `text.hpp`, as `StringComparer.Ordinal`) and `last_scores()` (the scores of the last call in
  returned order; none after a failed call).
- **Callback strategy.** `htn::CallbackStrategy` (ADR 0002, decision 3) is the base of strategies
  written in an engine's language: `order_external` writes up to one entry per feasible method and
  returns the length of its order, or a negative code (`Callback`, the compound in `error.element`).
  The core then checks the order with `htn::is_permutation_of` (each feasible entry once, as many
  times as it appears) and reports any other order as `Status::MethodOrdering` with the C# planner's
  message (`htn::method_ordering_error`; an index outside the domain reads `null`, and an order longer
  than the buffer ends with `...`, since the core never saw the rest).
- **Buffers and threads.** The random strategy, the declared heuristic and the callback strategy
  reuse their buffers (draws, scores, positions, merge scratch, permutation marks), so ordering does
  not allocate after warm-up (`OrderMethods_WarmedUp_DoesNotAllocate` in each test file counts
  `operator new`); they therefore order for one call at a time: a nested call on the same instance
  (from a score or a callback) is `Status::Reentrant` (`Strategy '<name>' is not reentrant.`). A
  declared heuristic with pure scores may be shared by agents planning on one thread; a random
  strategy belongs to one agent (rule 7).
- **C ABI 5.** `htn_strategy_*` and `htn_heuristic_*` ([native](native.md) rule 21a): a strategy handle
  is not bound to a domain, `htn_strategy_order` names the domain, state and context of each call.
- **Tests.** `native/tests/depth_first_strategy_tests.cpp`, `random_strategy_tests.cpp`,
  `declared_heuristic_strategy_tests.cpp` and `method_scores_tests.cpp` have every case of the C#
  test classes of #15 and #17 with their C# names, except `OrderMethods_NullTask_...` and
  `Constructor_NullRandom_...` (references in C++), with `OrderMethods_ThreeMethods_ReturnsSameInstance`
  read as `..._KeepsPortOrder`, the Unreal-specific cases of #64 and C# orders for seeds 42 and 7;
  `system_random_tests.cpp` the generator; `callback_strategy_tests.cpp` the callback strategy with
  the C# planner's strategy cases (`Plan_StrategyDropsMethod_...`, `Plan_StrategyDuplicatesMethod_...`);
  `capi_strategy_tests.cpp` the ABI.

#### Native planner

`htn/planner.hpp` and `htn/planning_cost.hpp` (#65) hold the planner with the C# planner's rules and
results; nothing in them is new behavior, so no divergence is added.

- **Options.** `htn::PlannerOptions{max_depth}` (default 64); `PlannerOptions::make(value, out,
  error)` refuses a value outside `[1, 1024]` with `Status::Argument` (`ArgumentKind::MaxDepth`) and
  the C# message `MaxDepth must lie in [1, 1024], got <value>.`
- **Planner.** `htn::Planner(domain, strategy, options)` (a null strategy is depth-first; the strategy
  must outlive the planner and serve it alone) plans with `plan(state, roots, context)`: one copy of
  the state (`assign` into its own simulated state), roots in order at depth 0, one trial per method
  attempt, rollback and truncation of tasks, records and candidates on failure, the depth limit
  before any filtering, a fresh slice of the feasible stack per expansion, exactly one strategy call
  per expansion (also with no feasible method) and the permutation check of rule 10 for every
  strategy (the built-in ones too), with the C# message and the strategy's `name()`. It returns
  `Ok`, `NoPlan` (the result keeps the prefix; `planned_roots()` counts the planned roots, so the
  unplanned ones are the rest) or an error; after an error the tasks, records and candidates are
  empty and neither `plan_built` nor `plan_decided` is raised. A root with index -1 stands for a
  task that is neither a primitive nor a compound: when the planner reaches it (after its
  `RootStarted` entry, as the C# planner throws then) it fails with `Status::UnknownTaskType`,
  `planned_roots()` being its position; adapters word the C# exception. A nested call is
  `Status::Reentrant`.
- **Records.** `htn::Decomposition{method, compound, start, end, depth, candidates_start,
  candidate_count, failed_count}`: the candidates are a slice of the planner's candidate pool
  (`candidates()`, or `candidates(record)` and `failed(record)`), the failed methods its first
  `failed_count` entries (rule 15), so keeping them allocates nothing after warm-up. Records come in
  post-order. `htn::MethodDecomposition` is the self-contained value (C# `MethodDecomposition`:
  `make` with the C# range messages, `rebased`, `failed()` as a prefix, `is_empty`, equality).
- **Events.** `plan_built()` (`htn::Event<PlanningStats>`), `plan_decided()`
  (`htn::Event<PlanDecision>`: the records and the candidate pool) and `trace_recorded()`
  (`htn::Event<PlanningTraceEntry>`). Subscriber presence is read at the start of the call; with no
  subscriber the planner collects no ID list, evaluates no failed condition and builds no payload.
  Payloads are views into the planner's buffers, valid only while the handler runs. `PlanningStats`
  carries the duration in 100 ns ticks (the core's steady clock, from the start of the call to just
  before the event), the feasible and tried method indices, backtracks and the deepest expansion;
  `PlanningTraceEntry` the kind (`htn::PlanningTraceKind`, the C# values), task, depth, method, span,
  feasible and offered methods, infeasible methods (`htn::InfeasibleMethod`, a slice of the entry's
  conditions: failed preconditions then failed invariants, through `htn::append_unsatisfied`), the
  failed preconditions of a rejected primitive and the simulated state (for String actuals). A
  handler stands for a C# handler that throws by calling `abort_plan(code)`: the call stops at the
  end of that invocation with `Status::Callback` (`code` in `error.a`), raising nothing more.
- **Cost.** `htn::PlanningCostRecorder::attach(planner)` returns an `EventSubscriptionSet` over both
  events; `on_plan_built`, `on_plan_decided` (records with more than one candidate are decisions),
  `reset` and `snapshot` (`htn::PlanningCost`, with `replans()`). `PlanningCost::to_string()` is the
  C# text, milliseconds computed from the ticks with integer arithmetic and rounded half away from
  zero at the second decimal, as `{0:0.00}` gives for `TimeSpan.TotalMilliseconds`, so the text
  depends on no locale.
- **Allocation.** For a data-only domain, a warm plan call allocates nothing with no subscriber
  (`Planner_WarmPlanOfDataOnlyDomain_DoesNotAllocate`, also with a strategy) and nothing with
  handlers that allocate nothing themselves (`Planner_WarmPlanWithNonAllocatingSubscribers_...`,
  and through the ABI `Capi_PlanWithSubscribers_DoesNotAllocateAfterWarmUp`). The recursion uses
  three frames per depth level (`plan_compound`, `try_methods`, `plan_task`); trace payloads are
  built in separate functions, so `MaxSupportedDepth` fits the default stacks.
- **C ABI 6.** `htn_planner_create(domain, strategy, max_depth)`, `htn_planner_candidates`,
  `htn_planner_state`, `htn_planner_subscribe`/`_unsubscribe` and the `htn_cost_recorder_*` functions
  ([native](native.md) rules 21b and 22).
- **Tests.** `native/tests/planner_tests.cpp` (every case of the C# `PlannerTests` with its C# name,
  `Throws<X>Exception` reading as the status), `planner_options_tests.cpp`,
  `method_decomposition_tests.cpp`, `planner_events_tests.cpp`, `planning_trace_tests.cpp` and
  `planning_cost_recorder_tests.cpp` (the C# classes of #16 and #18, `Plan_NoSubscribers_
  AllocatesLessThanWithSubscribers` counting `operator new`: none without subscribers), the abort and
  allocation cases above, and `capi_planner_tests.cpp` (the ABI). `planning_support.hpp` builds the
  C# test domains with the builder and holds the stub strategies.

#### Unity adapter

`HtnGraph.Native` wraps the strategies ([native](native.md) rule 24): `NativeStrategy` (abstract,
`IDisposable`, `OrderMethods(NativeWorldState state, int compound, IReadOnlyList<int> feasibleMethods,
int depth)` returning a new array of method indices), `NativeDepthFirstStrategy`,
`NativeRandomStrategy(int seed)` with `LastDraws`, `NativeDeclaredHeuristicStrategy(IReadOnlyDictionary<string,
NativeMethodScore>)` with `UnscoredValue`, `ScoredMethodIds`, `FindUnknownMethodIds(NativeDomain)` and
`LastScores`, `NativeMethodScores.Constant`, `FromKey` and `Custom(MethodScore)` (a C# core score
delegate, called back with a read-only `IReadOnlyWorldState` view of the native state), and
`NativeStrategyBridge(IMethodSelectionStrategy, Domain)`, which runs any C# strategy as a native
callback strategy: native indices are matched by ID with the compounds and methods of the given C#
core domain, the strategy gets the same view, and the returned methods become native indices again
(a null result or one longer than its input is reported by the bridge with the C# planner's message,
because the native buffer cannot hold it). The views throw `InvalidOperationException` after their
call. An exception of a score or strategy is rethrown unchanged after the native call, as for free
logic; the errors are the C# core's (`InvalidOperationException` for a NaN score,
`KeyNotFoundException` and `WorldValueException` for a key score, `MethodOrderingException`).
`StrategyParityTests` runs the #15 and #17 examples, seeded random sequences (nine seeds, 60 calls of
0 to 6 methods each, and the first positions of 10 000 calls) and C# strategies through the bridge
in both cores and compares orders, draws (with Unity's own `System.Random`), scores and exceptions.

The planner (#65): `NativePlanner(NativeDomain, NativeStrategy, maxDepth)` plans on native indices and
keeps each record's candidates and failed count (`NativeDecomposition.Candidates`, `FailedCount`,
`Failed`). `NativeCorePlanner` is the swap point of ADR 0002: the C# `Planner` API (`Domain`, `Strategy`,
`Options`, `Plan(IReadOnlyList<ITask>, IReadOnlyWorldState)` returning a `PlanningResult`, and the
`PlanBuilt`, `PlanDecided` and `TraceRecorded` events with the C# payloads) with the search in the
native core. It mirrors the C# domain with `NativeDomainBuilder.BuildFrom(Domain)` (or takes a native
domain built separately), runs `DepthFirstStrategy` as the native depth-first strategy and any other
C# strategy through `NativeStrategyBridge` (so a stateful strategy keeps its own state), matches roots
by ID (a task of another type becomes a root with index -1, so `UnknownTaskTypeException` comes after
its `RootStarted` entry, as in C#), copies the state's entries for the keys the domain knows, and maps
tasks, methods, compounds and constraints back to the C# objects. Keys of the input that the native
domain does not know (only a strategy can read them: no condition or effect names them) are read from
the input by the views given to bridged strategies and scores, and are kept in `FinalState`, which is
the input's copy with the simulated values written over it. Events: at the start of each call the
adapter subscribes `PlanBuilt` and `TraceRecorded` natively when, and only when, the C# event has
subscribers (`PlannerEventBridge`, one static `[MonoPInvokeCallback]` entry point), which is when the
core reads its own; `PlanDecided` is raised by the adapter from the returned result after the native
call, with `result.Decompositions` itself (as the C# planner passes it) when it had subscribers at the
start. A handler's exception aborts the native call and is rethrown unchanged. The branch-and-bound
options (#73) and C# free logic are refused (`NotSupportedException`). `NativePlanningCostRecorder`
attaches the core's recorder to native planners (no managed payload) and `Format(PlanningCost)` is the
core's text. `PlannerParityTests` runs every #16 and #18 worked example (73 scripts: each scenario with and without subscribers, the cost-recorder scripts, a handler that throws in each event, a subscriber added during a call and the reentrant call) and 60 seeded random domains built through `DomainBuilder` and `NativeDomainBuilder`
from one description (integer and Bool keys, preconditions, invariants, recursion, effects that fail,
depth limits 2 to 4, the depth-first, reverse, random and declared heuristic strategies, two calls
each) through both planners and compares the full text of results, exceptions, strategy calls, events
and cost; `CostText_NativeCore_MatchesTheCSharpCore` compares the cost text for 18 durations.
`PlannerFixtureParityTests` (conformance assembly) does the same for the first plan of every
conformance fixture (26 fixtures, with and without subscribers).

### Unreal

Over the native core ([unreal](unreal.md), "Native core adapter"); public headers in
`HtnGraphCore/Public/Planning/` include no core header.

1. **Interface.** `IHtnMethodSelectionStrategy::OrderMethods(const FHtnNativeDomain& Domain, int32
   Compound, TConstArrayView<int32> FeasibleMethods, int32 Depth, const FHtnNativeWorldStateView&
   State, TArray<int32>& OutOrdered)` returns `FHtnVoidResult`; strategies write into `OutOrdered`,
   which is emptied first (`Reset`, then sized to the input; empty after an error). Method indices
   are those of the native domain; the planner of #65 passes its simulated state as the view.
2. **Stable sort.** The core's merge sort (above); `TArray::Sort` is never used.
3. **Random generator.** `FHtnRandomStrategy(int32 Seed)` uses the core's `System.Random`
   reproduction, not `FRandomStream`: orders equal the C# core's and the Unity adapter's for the same
   seed (`OrderMethods_Seed42_ReturnsTheCSharpOrders`). `FHtnRandomStrategy(TFunction<double()>)` takes
   the draws from engine code, the counterpart of C#'s `RandomStrategy(System.Random)` (public, so
   tests need no private header).
4. **Score errors.** `FHtnMethodScore` is a constant, a key (`FHtnMethodScores::Constant`, `FromKey`;
   `checkf` on `NAME_None`) or a `TFunction<THtnResult<double>(const FHtnNativeWorldStateView&)>`
   (implicit from a lambda); `Evaluate(View)` runs one. `OrderMethods` of the declared heuristic stops at
   the first score error and returns it: a function's own error unchanged, a missing key as
   `MissingWorldKey` with `Key` set (`Score key '<key>' is missing from the world state.`), a Bool or
   String value as `WorldValue`, a NaN score as `InvalidOperation` (`Score of method '<methodId>' is
   NaN.`). An unbound function score is `checkf` (`Score of method '<methodId>' is null.`).
5. **Values for the debugger.** `GetLastDraws` (input order) and `GetLastScores` (returned order) keep
   the values of the last call; diagnostics only.
6. **Threading.** `FHtnDepthFirstStrategy` holds nothing and may be shared across agents and
   threads; `FHtnRandomStrategy` belongs to one agent; `FHtnDeclaredHeuristicStrategy` orders for
   one call at a time (its buffers and last scores), so agents may share it on one thread when its
   scores are pure. The random and heuristic strategies are move-only.
7. **Allocation.** Depth-first allocates nothing when `OutOrdered` has the capacity; the others reuse
   the core's buffers and allocate only to grow them.

The planner (#65): `FHtnPlanner(TSharedRef<const FHtnNativeDomain>, TSharedRef<IHtnMethodSelectionStrategy>,
FHtnPlannerOptions)` with `Plan(TConstArrayView<FHtnNativeTaskRef>, const FHtnNativeWorldState&)` returning
`THtnResult<FHtnPlanningResult>` (`Domain`, primitive indices `Tasks`, `Decompositions`, an owned
`FinalState`, `PlannedRoots`, `UnplannedRoots`, `HasPlan()`), `FHtnMethodDecomposition` (indices,
`GetCandidates`, `GetFailed` as a prefix, `Rebased`, `==`), `FHtnPlanningStats` (method IDs as `FName`),
`EHtnPlanningTraceKind`, `FHtnInfeasibleMethod`, `FHtnPlanningTraceEntry`, `FHtnPlanningCost` and
`FHtnPlanningCostRecorder`, and the events `OnPlanBuilt()`, `OnPlanDecided()`, `OnTraceRecorded()`.

8. **Errors.** `Plan` returns the first error met (the strategy's own error unchanged, then the core's
   mapped as above) and raises neither `OnPlanBuilt` nor `OnPlanDecided`; trials close as the core
   unwinds, so the input is untouched.
9. **Reentrancy.** A nested `Plan` on the same planner is `checkf(!bPlanning, TEXT("FHtnPlanner::Plan is
   not reentrant."))`; different planners may plan concurrently over one domain.
10. **Strategy and permutation check.** The planner runs its `IHtnMethodSelectionStrategy` as the core's
    callback strategy, so the core checks every order with the C# message;
    `IHtnMethodSelectionStrategy::GetDebugName()` (default `strategy`, the built-ins return the C# type
    names) names it.
11. **Null roots.** A default `FHtnNativeTaskRef` (index `INDEX_NONE`) among the roots returns
    `UnknownTaskType` (`Task '<none>' has unsupported type null; expected Primitive or Compound.`) when
    the planner reaches it.
12. **Timing.** `Duration` is the core's measurement (a steady clock, 100 ns ticks, from the start of the
    call to just before `OnPlanBuilt`), the same in every engine, instead of `FPlatformTime::Cycles64`.
13. **Payloads.** The engine events are subscribed on the core only while they have subscribers (read at
    the start of the call), so without subscribers no `FHtnPlanningStats` or trace entry is built
    (`GetBuiltPayloadCount()`, diagnostics for the specs). `OnPlanDecided` is raised with a const
    reference to the result's `Decompositions` before the result is returned (no copy); handlers that
    keep data copy it.
14. **Stack.** Three core frames per depth level; `Plan_RecursiveLoopAtMaxSupportedDepth_SucceedsOnWorkerThread`
    plans at depth 1024 on an `FRunnableThread` with the engine's default stack size.
15. **Cost text.** `FHtnPlanningCost::ToString` is the core's text (integer formatting, no locale), equal
    under `pt-BR` and `en-US` (`ToString_UnderPortugueseLocale_UsesDot`).
16. **Ownership.** The planner holds the domain and the strategy by `TSharedRef`; a planner belongs to
    one agent and a stateful strategy to one planner.

Specs (`HtnGraphTests/Private/Core/Planning/`): `HtnGraph.Core.Planner`, `HtnGraph.Core.PlannerOptions`,
`HtnGraph.Core.MethodDecomposition`, `HtnGraph.Core.PlannerEvents`, `HtnGraph.Core.PlanningTrace` and
`HtnGraph.Core.PlanningCostRecorder` mirror the C# test classes of #16 and #18 (`Throws<X>Exception` read
as `Returns<Kind>Error`, `Constructor_` as `Make_`; the reentrant and end-before-start cases are `checkf`;
`Plan_UnknownTaskType_...` reads `Plan_NullRootTask_ReturnsUnknownTaskTypeError`, the effect cases
`Plan_EffectFails_...`, `Plan_StrategyThrows_...` `Plan_StrategyFails_...`,
`Attach_DisposeHandle_...` `Attach_ResetHandle_...`, `Plan_NoSubscribers_AllocatesLessThanWithSubscribers`
`Plan_NoSubscribers_BuildsNoPayload`), with the Unreal-specific cases
(`Plan_ResultKeepsDomainAlive_AfterCallerReleasesIt`, `..._SucceedsOnWorkerThread`,
`ToString_UnderPortugueseLocale_UsesDot`); `HtnStubStrategies.h` and `HtnPlanningSpecSupport.h` hold the
stubs and helpers. The conformance runner's native path plans every fixture's first plan with
`FHtnPlanner` (#65 rule 5) and compares tasks, records with candidates and failed methods, the first
planning stats and, for a fixture that builds one plan, the cost: all 26 fixtures run.

Strategy specs: `HtnGraph.Core.DepthFirstStrategy`,
`HtnGraph.Core.RandomStrategy`, `HtnGraph.Core.DeclaredHeuristicStrategy` and
`HtnGraph.Core.MethodScores` mirror the C# test classes (`Throws<X>Exception` read as
`Returns<Kind>Error`, a missing key as `MissingWorldKeyError`; the null-argument cases are not
applicable), with the Unreal-specific cases of #64 (`GetLastDraws_AfterCall_HasOneDrawPerMethod`,
`OrderMethods_NonEmptyOutput_IsEmptiedFirst`, `GetLastScores_AfterCall_FollowsReturnedOrder`,
`OrderMethods_ScoreError_ReturnsFirstError`); `HtnTestDomains.h` builds the small domains.
