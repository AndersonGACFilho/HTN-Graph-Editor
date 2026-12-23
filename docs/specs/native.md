# Native core

## Scope

The native C++ core decided in [ADR 0002](../adr/0002-native-core-shared-by-engines.md): its
skeleton and Unity proof (#146), the glibc floor of its Linux binaries (#152), world values and the
world state with the full semantics of the C# core (#60, behavior in [world](world.md)),
conditions, constraints, effects and effect sets with their free logic (#61, behavior in
[conditions](conditions.md) and [effects](effects.md)), and the domain model, its builder and its
validator (#62, behavior in [domain](domain.md)), typed events with RAII subscriptions (#63,
behavior in [events](events.md)), and the method selection strategies with a reproduction of .NET's
seeded `System.Random` (#64, behavior in [planning](planning.md)), and the full planner with its strategy,
decomposition records with candidates and failed methods, events, trace and planning cost (#65, behavior
in [planning](planning.md) and [events](events.md)), and the executable plan with its two-level validation
(#66, behavior in [execution](execution.md)), and the agent loop with actions driven through engine
callbacks, shared fact channels, planning queues and authority (#68, behavior in [execution](execution.md)
and [networking](networking.md), immediate full replanning only). It covers the `native/` layout and CMake build,
world values of the four kinds with every condition and effect operator, interned strings, a world
state with an undo log of nested trials, conditions and named constraints with their library,
evaluation and unsatisfied-condition report, effects and named effect sets with their library,
free-logic constraints and effect sets through C callbacks, stable IDs, the task model (compounds,
methods with preconditions, invariants and ordered subtasks, primitives with an action ID), the
domain builder with `Include` and the merge of equal definitions, the validator, the planner with
method backtracking, a strategy, records, statistics, a trace and planning cost, the executable plan
with its cursor and the validation of the remaining plan, events with C ABI subscriptions, the depth-first, random and declared heuristic strategies
and strategies written in an engine's language, the C ABI, the C# adapter assembly `HtnGraph.Native`, the
Unreal adapter module that compiles the core with UBT (#150, engine note below), and the
per-platform build matrix with what was verified. Partial replanning and the replan policies (#74), the
cost-ordered strategy and branch and bound (#73), replacing the C# agent inside `HtnAgentBehaviour` (after
#74), the engine action layers (#67 for Unreal's UObject actions) and the Godot adapter are out of scope.

## Concepts

- **Core**: `native/core/`, namespace `htn`, standard C++20 and the standard library only, no
  engine types. It never throws: every failure is a `Status` plus an `ErrorInfo`.
- **C ABI**: `native/capi/`, the `extern "C"` functions of `htn/htn.h` (prefix `htn_`) over the
  core. Engines that cannot link C++ directly (Unity) use it.
- **Adapter**: engine code over the core that interns names, owns handles and turns error codes into
  the engine's errors. For Unity: the assembly `HtnGraph.Native`, over the C ABI. For Unreal: the
  module `HtnGraphCore`, which links the C++ core directly (no C ABI).
- **Handle**: an opaque pointer to a builder, domain, state, planner, validation report, strategy,
  cost recorder, executable plan or plan validation, created and destroyed through the ABI.
- **Builder**: the single-owner recorder of one domain's declarations (`htn_builder`, the core's
  `htn::DomainRecorder`); building it once creates the domain or lists every problem.
- **Domain**: built, immutable and shareable (`htn_domain`, `htn::Domain`): keys, String literals,
  the constraint and effect set libraries, compounds, methods and primitives, each kind indexed from
  0 in the order of [domain](domain.md) rule 12.
- **Interned key**: a world state key name mapped once, in the builder, to a dense `int32` id;
  states and conditions use only the id.
- **Interned string**: a String value is an `int32` id. The builder interns its literals (ids
  `0..N-1`); each state interns other texts (engine sensors) into its own overflow pool (ids `N` and
  up), looking in the domain first, so equal text has equal id within a state.
- **Core message**: the text of a failure, formatted by the core exactly as the C# core words it and
  carried by `ErrorInfo::message`; adapters show it unchanged.
- **Constraint and effect set libraries**: a domain's named constraints and effect sets, each with a
  dense `int32` id and a unique (ordinal) name: the registered ones in order of first registration,
  then those used by object only; methods and primitives reference them by id. While building,
  constraints and effect sets also exist as objects (the C# `Constraint` and `EffectSet` instances,
  numbered in creation order) that declarations reference.
- **Free logic**: a constraint or an effect set written in the engine's language and called back by
  the core (`htn_check_fn` reads the state, `htn_apply_fn` writes it), with a name and an origin
  (the source file and line of a lambda, or the full type name of a class).
- **Call context**: a pointer given to one plan, evaluation, application or ordering call and passed
  to every free-logic, score and strategy callback of that call; adapters use it to route a caught exception back to the planner
  or state that made the call.

```text
native/
  CMakeLists.txt          targets htn_core, htncore_static, htncore; options below
  core/include/htn/       api.hpp status.hpp operators.hpp value.hpp text.hpp string_pool.hpp
                          world_state.hpp free_logic.hpp conditions.hpp constraints.hpp effects.hpp
                          stable_id.hpp domain.hpp builder.hpp validation.hpp planner.hpp
                          events.hpp strategies.hpp planning_cost.hpp execution.hpp agent.hpp
  core/src/               one .cpp per header except api.hpp, status.hpp and events.hpp
                          (header-only); stable_id_tables.inc (generated)
  capi/include/htn/htn.h  the C ABI
  capi/src/htn_capi.cpp
  tests/                  self-contained runner (test_framework.hpp), one executable htn_tests;
                          one file per C# test class of #7 to #15, #17 and #59 (world_value_tests.cpp,
                          constraint_tests.cpp, domain_builder_tests.cpp, event_tests.cpp,
                          random_strategy_tests.cpp, planner_tests.cpp, planner_events_tests.cpp,
                          planning_trace_tests.cpp, planning_cost_recorder_tests.cpp,
                          executable_plan_tests.cpp, plan_validator_tests.cpp, ...),
                          system_random_tests.cpp, callback_strategy_tests.cpp,
                          capi_strategy_tests.cpp, capi_planner_tests.cpp, capi_execution_tests.cpp,
                          logic_support.hpp, strategy_support.hpp, planning_support.hpp
                          (free logic written in C++), domain_support.hpp (builders, definitions),
                          execution_support.hpp (test tasks and records in a domain),
                          allocation_counter.cpp (counts operator new)
  tools/build_unity_plugins.sh   all Unity plugin binaries
  tools/build_linux_release.sh   the Linux binary, in the manylinux_2_28 container
  tools/check_glibc.py           glibc floor check of a Linux binary; tests in tools/tests/
  tools/generate_stable_id_tables.py   writes core/src/stable_id_tables.inc (Unicode data of FromName)
```

## Behavior

### Build

1. CMake 3.20+, C++20, no compiler extensions, hidden symbol visibility, `-fno-fast-math`, and
   `-ffp-contract=off` (no fused multiply-add, so Float results match on every platform), and
   `-Wall -Wextra -Wpedantic -Wshadow -Wconversion -Wsign-conversion` (`/W4 /fp:precise` on MSVC).
   `HTN_WARNINGS_AS_ERRORS=ON` turns warnings into errors (CI and the plugin script set it).
   `HTN_SANITIZE_THREAD=ON` (gcc or clang) compiles and links every target with
   `-fsanitize=thread`; with clang it links the shared ThreadSanitizer runtime (`-shared-libsan`,
   with an rpath to it), because the static one defines its own `operator new`, which collides with
   the tests' counting one.
2. Targets: `htn_core` (static, the core alone, for C++ adapters), `htncore_static` (static, C ABI
   and core in one archive, defines `HTN_STATIC`; for platforms that link plugins statically and
   for the tests) and `htncore` (shared, only the `htn_*` symbols exported; on Linux with gcc it
   links libstdc++ and libgcc statically and hides their symbols, so the `.so` is one
   self-contained file; on Android it hides the symbols of the static libc++ the same way and
   links with 16 KB pages, `-Wl,-z,max-page-size=16384`). Options: `HTN_BUILD_SHARED` (on),
   `HTN_BUILD_TESTS` (on), `HTN_WARNINGS_AS_ERRORS` and `HTN_SANITIZE_THREAD` (off).
3. The core has no mutable static or global state; tests may (the case registry). Every class and
   free function of the C++ API that is defined out of line is marked `HTN_CORE_API`
   (`htn/api.hpp`): empty for the CMake builds, the export or import attribute when an engine
   compiles the core as a shared library of its own and defines `HTN_CORE_BUILD_SHARED` (where it
   compiles the core) or `HTN_CORE_USE_SHARED` (where it links it). The CMake binaries are unchanged
   by it (the same `libhtncore.so`, byte for byte, with and without the annotations).
4. `native/tests` builds one executable, `htn_tests` (registered with CTest), from a minimal runner
   with no third-party code (904 cases with #66, 831 with #65). `htn_tests <filter>` runs the cases whose name contains the filter.
   Fixture 01 is transcribed by hand into `tests/capi_tests.cpp` (domain, plan and records); a JSON
   loader belongs to the native conformance runner that replaces the C# one, not to this skeleton.
   `tests/c_header_check.c` compiles `htn.h` as C99. Every test of the #7 to #15 and #17 test plans
   and of #59 has a case with the same name (`Throws<X>Exception` in a name reads as the status the core
   returns; a free-logic exception reads as a negative callback code; a C# object built with `new`
   reads as a `DomainDefinition` element); only the cases of C#-only API are left out (null strings,
   keys, conditions, effects, builders' `define` and constraint-entry conditions, implicit
   conversions, a wrong-kind accessor, the indexer, a null symbol, the compiler's caller capture, a
   class `Name` read once, a null domain, `Task(ITask)`, a compound frozen by another domain, lambda
   actions). `tests/allocation_counter.cpp` replaces the global `operator new` of the test binary
   with a counting one (every form, the aligned ones included; the count is atomic because the event
   tests allocate from several threads), so "does not allocate" cases compare the count before and
   after a warmed-up call. The tests link `Threads::Threads`. CI runs them with gcc and clang
   (Release), clang with ASan and UBSan (Debug), clang with ThreadSanitizer (Debug,
   `HTN_SANITIZE_THREAD=ON`) and in the manylinux container; locally the ThreadSanitizer run is
   `cmake -S native -B native/build-tsan -DCMAKE_BUILD_TYPE=Debug -DCMAKE_C_COMPILER=clang
   -DCMAKE_CXX_COMPILER=clang++ -DHTN_SANITIZE_THREAD=ON -DHTN_WARNINGS_AS_ERRORS=ON`, then
   `cmake --build native/build-tsan` and `ctest --test-dir native/build-tsan --output-on-failure`.

### World state

5. Values are Bool, Int (64-bit), Float (double) and String (an interned id), with the kind codes
   of `WorldValueKind` (0 to 3), and every operator follows [world](world.md) rules 1 to 24 with the
   C# core's results and messages (Native engine note there): exact Int-Float ordering, checked
   64-bit arithmetic, Python's floor `%` and `//`, the `**` cases in order, NaN rules, Bool never a
   number, Strings only with `=`, `!=` and Set.
6. Keys are interned in the domain (any UTF-8 text, the empty one included); interning a name twice
   returns the same id. A state is created for a domain with one slot per interned key, every key
   missing, and an empty overflow string pool.
7. The world state follows [world](world.md) rules 25 to 42: `set` is the only write path and bumps
   the version; while a trial is open every write is logged; closing a trial rolls it back unless
   committed, undoing those of committed inner trials too, and restores missing keys; trials are
   ids that are never reused, with the misuse of rules 30 and 31 reported as `InvalidOperation`.
   `assign` copies a state of the same domain (values and overflow strings) reusing capacity.

### Conditions and effects

8. Conditions, constraints, their library, list evaluation and the unsatisfied-condition report
   follow [conditions](conditions.md) rules 1 to 23 and 26, effects, effect sets and their library
   [effects](effects.md) rules 1 to 19, with the C# core's results and messages (Native engine notes
   there). Condition operators have the codes of `ConditionOperator` (0 to 5), effect operators those
   of `EffectOperator` (0 to 8), effect set types those of `EffectType` (0 plan-only, 1
   plan-and-execute).
9. A condition or effect list is given whole: the core checks its elements in order, keeps the first
   failure (the C# builder's faulty call), then checks the name and the library, and adds nothing on
   failure. Free logic is checked as in the C# core: a constraint must not change the state's version,
   an effect set must not change its trial depth.

### Domain

10. The model, builder and validator follow [domain](domain.md) rules 2 to 46 with the C# core's
    IDs, order, problems, report and messages (Native engine note there). Compounds and primitives
    have separate ID spaces (a compound and a primitive may share an ID); method IDs are unique in
    the domain; a method's prefix may differ from its compound's ID (the validator warns).
11. A method's preconditions and invariants and a primitive's preconditions are constraints of the
    domain's library, referenced by id and evaluated in declaration order (data or free logic); a
    method is feasible when its preconditions and then its invariants hold, and a primitive's first
    failing constraint makes it fail. A primitive's effects are effect sets referenced by id, applied
    in declaration order when it is planned (every type; execution is not native yet).
12. A builder builds once (`htn_builder_build`); every later call on it fails with `HTN_ERR_FROZEN`.
    The domain it returns is immutable: states, planners and reports only read it, on any thread. A
    build with problems returns `HTN_ERR_DEFINITION` and no domain; the builder lists the problems.

### Planner

13. The planner follows [planning](planning.md) ("Native planner"); this section lists its ABI-facing
    parts. A plan call copies the given state once into the planner's simulated state and never writes the
    given state. Roots (`htn_task_ref`: a primitive or a compound by index) are planned in order at
    depth 0; when one fails, planning stops, the result
    keeps the planned prefix, and the planned-root count says how many roots planned
    ([planning](planning.md) rules 11 to 13).
14. For each compound, the feasible methods (preconditions, then invariants) are collected first,
    then ordered by the planner's strategy (depth-first by default; rule 21a) and checked as a
    permutation, then tried in that order. Each attempt opens a trial; a failed subtask rolls the trial back and truncates
    the plan, the records and the candidate pool to their lengths before the attempt; a successful method
    appends its record `{method, compound, start, end, depth, candidate_start, candidate_count,
    failed_count}` after its subtasks' records (post-order), its candidates (the strategy's order) to the
    pool.
    Fixture 01 gives `[go_to_key, pickup_key, go_to_door, open_door, go_to_goal]` with the records
    `ensure_has_key.acquire_key [0,2) 1`, `ensure_door_open.open_door [2,4) 1`,
    `escape.prepare_and_exit [0,5) 0` ([planning](planning.md) rules 18 to 21).
15. A compound at a depth equal to or above the depth limit fails without being expanded; the limit
    lies in `[1, 1024]`, default 64 ([planning](planning.md) rule 25).
16. An error from a condition, an effect, a constraint or effect set's free logic (a negative code,
    or the misuse of rule 9) aborts the call, naming the primitive or method and the constraint or
    effect set; the result is then empty and the given state untouched. Planning from inside the planner's
    own plan call (from a callback) fails with `HTN_ERR_REENTRANT`. A root with index -1 (a task of an
    unknown type) fails with `HTN_ERR_UNKNOWN_TASK_TYPE` when reached (`htn_planner_planned_roots` is its
    position); an event handler returning a negative value fails the call with `HTN_ERR_CALLBACK`.
17. The planner owns its buffers (simulated state, overflow strings, undo log, trial frames, plan,
    records, candidate pool, feasible and ordered stacks, permutation marks, statistics, trace
    conditions, the roots converted from the ABI) and the ABI planner handle its payload view buffers,
    and reuses them, so planning a data-only domain does not allocate after warm-up, with or without
    subscribers whose handlers do not allocate;
    the native tests check it by counting `operator new` (`Planner_TrialCycleOverThePlan_...`,
    `Plan_StateWithOverflowStrings_...`, `Planner_WarmPlanOfDataOnlyDomain_DoesNotAllocate`,
    `Planner_WarmPlanWithNonAllocatingSubscribers_DoesNotAllocate`,
    `Capi_PlanWithSubscribers_DoesNotAllocateAfterWarmUp`). A plan call refuses a state of another domain
    (`HTN_ERR_ARGUMENT`).

### Events

17a. `htn/events.hpp` (header-only) has `htn::Event<Payload>`, `htn::EventSubscription` and
    `htn::EventSubscriptionSet`, with [events](events.md) rules 1, 2 and 4 to 13 (Native engine note
    there): ordered invocation over a copy-on-write snapshot taken under a mutex, RAII handles that
    hold a weak reference to the event's state and may outlive it, no exceptions, no allocation in
    `invoke`. The native planner publishes its three events with them, and ABI 6 exposes
    subscriptions to them (rule 21b) and the Unity bridge uses them (#65). Adding the header
    left the Linux `libhtncore.so` byte-identical (host gcc and clang builds, and the container
    build equal to the committed plugin), so the Unity plugins were not rebuilt.

### Strategies

17b. `htn/strategies.hpp` has the strategy contract (`htn::MethodSelectionStrategy`), the
    depth-first, random and declared heuristic strategies with their scores, `htn::SystemRandom`
    (.NET's seeded `System.Random`, reproduced bit for bit so random orders equal the C# core's in
    every engine) and `htn::CallbackStrategy`, whose orders the core checks with the C# planner's
    permutation rule and message ([planning](planning.md) rules 1 to 10 and 30 to 36, Native engine
    note there). Strategies are not bound to a domain; each call names its domain, compound, feasible
    method indices, depth, read-only state and context and writes into a caller buffer. Depth-first
    holds nothing; the others reuse their buffers (no allocation after warm-up) and refuse a nested
    call on the same instance (`HTN_ERR_REENTRANT`). The planner calls its strategy since #65.

### Planner events and cost

17c. `htn/planner.hpp` raises `plan_built` (`htn::PlanningStats`), `plan_decided`
    (`htn::PlanDecision`) and `trace_recorded` (`htn::PlanningTraceEntry`) with the C# planner's rules
    ([planning](planning.md) "Planning events", [events](events.md) Native engine note): presence read
    at the start of a call, payloads (views) built only then, `abort_plan(code)` for a handler that
    must fail the call. `htn/planning_cost.hpp` sums them in `htn::PlanningCostRecorder` and formats
    `htn::PlanningCost` with the C# text.

### Agent

17d. `htn/agent.hpp` has the agent loop of #22 to #24 with immediate full replanning ([execution](execution.md)
    "Native agent"): `htn::Agent` (create, tick, roots, requests, resume, dispose, listeners, events
    `ticked`, `plan_changed`, `stopped` and `blackboard_changed`, `abort_tick` for a handler that must fail
    the tick), `htn::ActionRegistry` (action IDs to engine callbacks, the C# ID pattern and messages; it is
    the validator's action catalog), `htn::ActionExecution`, `htn::SharedFactChannel`,
    `htn::PlanningQueue` with an injectable clock, `htn::AgentOptions` and the authority as a value or a
    callback. Actions stay in the engine: the core calls one function per action ID in the phases Rent,
    Start, Tick, End, Abort and Return, in the order the C# `ActionExecution` and `ActionInstancePool` are
    driven, and the engine keeps the instance pool. The agent plans with a planner it does not own and
    reads and writes a blackboard it does not own; every callback gets the agent's call context. A tick
    that neither replans nor changes anything allocates nothing after warm-up
    (`Tick_WarmIdleTick_DoesNotAllocate`, `Capi_AgentTick_WarmIdleTick_DoesNotAllocate`).

### C ABI

18. Every argument is blittable: integers, doubles, pointers and plain structs passed by pointer.
    `htn_value` is 16 bytes (`kind`, `reserved`, union of `int64 i` for Bool, Int and String (its
    id) and `double f`), `htn_record` 24 bytes, `htn_error` 64 bytes (`group`, `group_kind` and
    `argument` added in ABI 3), `htn_condition` 24 bytes, `htn_effect` 48 bytes,
    `htn_unsatisfied` 32 bytes, `htn_group_info` 24 bytes, and since ABI 4 `htn_task_ref` 8 bytes
    (`kind`, `index`), `htn_compound_summary` 8, `htn_method_summary` 16, `htn_primitive_summary` 16
    and `htn_issue` 8 (`severity`, `element_kind`); since ABI 6 `htn_record` is 32 bytes (`reserved`
    replaced by `candidate_start`, `candidate_count`, `failed_count`), `htn_infeasible` 16 and
    `htn_planning_cost` 40, and the payload views `htn_planning_stats`, `htn_plan_decision` and
    `htn_trace_entry` put their integers first and their pointers last (24, 8 and 48 bytes plus 2, 2
    and 5 pointers, on 32- and 64-bit targets alike); since ABI 7 `htn_plan_cursor` is 24 bytes and
    `htn_violation` 32; the C++ side asserts these sizes. A String
    value is valid only with an id the receiving domain or state knows (`HTN_ERR_ARGUMENT`
    otherwise).
19. Buffers belong to the caller. `htn_planner_tasks` and `htn_planner_records` take a capacity,
    always write the full count, and return `HTN_ERR_CAPACITY` when the buffer is too small; so do
    `htn_planner_candidates` (ABI 6) and, since ABI 7, `htn_executable_plan_tasks`, `_records`,
    `_candidates`, `_remaining_records`, `htn_validation_conditions` and `htn_validation_keys`. IDs, key
    names and texts in are null-terminated UTF-8, copied by the core. Text out
    (`htn_state_string_utf8`, `htn_state_value_text_utf8`, `htn_state_text_utf8`, the three
    `*_last_error_message`, the `*_name_utf8`, `*_origin_utf8` and `*_text_utf8` of constraints,
    effect sets, conditions, effects and report entries, and since ABI 4 the `*_id_utf8`,
    `*_name_utf8`, `htn_primitive_action_id_utf8`, `htn_domain_key_utf8`, `htn_domain_string_utf8`,
    `htn_builder_problem_utf8` and the `htn_report_*_utf8` texts) goes to a caller buffer of `capacity` bytes:
    `*out_length` is always the text's length in bytes without terminator; the text and a terminating
    0 are written when `capacity > length`, otherwise the call returns `HTN_ERR_CAPACITY` and writes
    nothing. `htn_domain_get_constraint` and `htn_domain_get_effect_set` return `HTN_ERR_NOT_FOUND`
    and copy the core message the same way into their own buffer, so a lookup on a shared domain
    writes nothing to it; `htn_stable_id_from_name` and `htn_stable_id_qualify` copy their core
    message into the output buffer on `HTN_ERR_ARGUMENT`. The action catalog of `htn_domain_validate`
    is a caller buffer of `count` NUL-terminated IDs back to back (NULL for no catalog). `htn_constraints_find_unsatisfied` evaluates the constraints once
    and returns `HTN_ERR_CAPACITY` with the full count when the buffer is too small; a buffer of the
    total condition count (one entry per free-logic constraint) always suffices.
20. Every fallible function returns an `int32_t` status: `HTN_OK` (0), `HTN_NO_PLAN` (1) or a
    negative `HTN_ERR_*`. `htn_builder_last_error`, `htn_state_last_error` and
    `htn_planner_last_error` return the details of the last failure of that handle, and the matching
    `*_last_error_message` its core message (empty for failures the core leaves unworded: callback
    codes, malformed arguments). A built domain keeps no last error (it is shared and never written):
    a domain query with an index out of range returns `HTN_ERR_ARGUMENT` alone. Evaluating
    constraints and applying effect sets on a state report their failures in that state's last
    error. `htn_error.argument` names the C# parameter an `HTN_ERR_ARGUMENT` is about (`HTN_ARG_*`;
    ABI 4 adds `CONSTRAINT_NAME`, `EFFECT_SET_NAME`, `NAME_OR_ID`, `COMPOUND_NAME_OR_ID`, `ACTION_ID`,
    `PREFIX`, `ID` and `ELEMENT` for a declaration index or object id the builder does not know; ABI 5
    adds `SCORES` for a repeated method ID or a missing score function and `SCORE_KEY` for a blank
    score key; ABI 7 adds `DECOMPOSITIONS` and `REMAINING_DECOMPOSITIONS` for a record ending beyond an
    executable plan's tasks or the remaining tasks),
    `htn_error.element` the primitive (`HTN_ELEMENT_PRIMITIVE`, 1), method (2) or compound (3) a
    failure came from, and `htn_error.group` the constraint or effect set (for a repeated name,
    `group_kind` names the library). No C++ exception crosses the boundary: built with exceptions,
    every entry point catches; built without (WebGL), allocation failure aborts.
21. Builders, states, planners, reports, strategies, executable plans and validations are single-owner;
    a domain must outlive its states, planners, reports, executable plans and validations, and its
    free-logic user pointers must outlive every domain that includes it. `htn_abi_version` returns
    `HTN_ABI_VERSION` (8; 7 was #66, 6 #65, 5 #64, 4 #62, 3 #61, 2 #60, 1 the skeleton of #146). ABI 8 (#68)
    added the agent, actions, channels and queues (rule 21d): `htn_actions_create`, `_destroy`, `_add`,
    `_count`, `_find`, `_last_error`, `_last_error_message`; `htn_agent_create`, `_destroy`, `_dispose`,
    `_tick`, `_result`, `_get_info`, `_plan`, `_roots`, `_set_roots`, `_request_replan`, `_resume`,
    `_set_authority`, `_note_external_change`, `_listen`, `_stop_listening`, `_subscribe`, `_unsubscribe`,
    `_last_error`, `_last_error_message`; `htn_channel_create`, `_destroy`, `_raise`, `_subscribe`,
    `_unsubscribe`, `_last_error`, `_last_error_message`; `htn_queue_create`, `_destroy`, `_process_frame`,
    `_pending_count`, `_is_queued`, `_failed_agent`, `_subscribe`, `_unsubscribe`, `_last_error`,
    `_last_error_message`; the structs `htn_action_call` (24 bytes), `htn_agent_info` (40),
    `htn_queue_frame` (16) and the views `htn_tick_result` (56 bytes plus 4 pointers), `htn_plan_change`
    (16 plus 4), `htn_shared_fact` (24 plus 2) and `htn_agent_options` (8 plus 6); the callbacks
    `htn_action_fn`, `htn_authority_fn` and `htn_clock_fn`; the codes `HTN_STATUS_*`, `HTN_EXECUTION_*`,
    `HTN_STOP_*`, `HTN_TRIGGER_*`, `HTN_ACTION_*`, the event kinds `HTN_AGENT_EVENT_*`,
    `HTN_QUEUE_EVENT_FRAME_PROCESSED` and `HTN_CHANNEL_EVENT_FACT_RAISED` (events reuse `htn_event_fn`),
    and the arguments `HTN_ARG_STALL_LIMIT`, `_MAX_PLANS_PER_FRAME`, `_MAX_MILLISECONDS_PER_FRAME` and
    `_SHARED_FACT_KEY` (30 to 33); no existing function or struct changed. ABI 7 (#66)
    added the executable plan and the plan validation (rule 21c): `htn_executable_plan_create`, `_copy`,
    `_destroy`, `_assign`, `_assign_planner`, `_advance`, `_start_current`, `_cursor`, `_tasks`,
    `_records`, `_candidates`, `_remaining_records`, `_is_opened`, `_last_error`, `_last_error_message`,
    `htn_validation_create`, `_destroy`, `htn_validate_plan`, `htn_validate_remaining`,
    `htn_validation_violation`, `_conditions`, `_keys`, `_state`, `_last_error`, `_last_error_message`,
    the structs `htn_plan_cursor` and `htn_violation`, the kinds `HTN_VIOLATION_INFEASIBLE_TASK` (0) and
    `HTN_VIOLATION_UNJUSTIFIED_METHOD` (1) and the arguments `HTN_ARG_DECOMPOSITIONS` and
    `HTN_ARG_REMAINING_DECOMPOSITIONS` (28, 29); no existing function or struct changed. ABI 6 (#65) changed `htn_planner_create` to take a strategy
    (`htn_planner_create(domain, strategy, max_depth)`, NULL for depth-first) and `htn_record` to carry
    the candidates, and added `htn_planner_candidates`, `htn_planner_state`, `htn_planner_subscribe`,
    `htn_planner_unsubscribe`, the cost recorder (`htn_cost_recorder_create`, `_destroy`, `_attach`,
    `_detach`, `_reset`, `_snapshot`) and `htn_planning_cost_text_utf8` (rule 21b), the status
    `HTN_ERR_UNKNOWN_TASK_TYPE` (-18), the arguments `HTN_ARG_MAX_DEPTH`, `_START_INDEX`, `_END_INDEX`,
    `_DEPTH` and `_FAILED` (23 to 27), the event kinds `HTN_EVENT_*` and the trace kinds `HTN_TRACE_*`.
    ABI 5 (#64) added the strategies (rule 21a), the status
    `HTN_ERR_METHOD_ORDERING` (-17) and the arguments `HTN_ARG_SCORES` and `HTN_ARG_SCORE_KEY`; no
    existing function or struct changed.
    ABI 4 replaced the incremental domain (`htn_domain_create`, `_intern_*`, `_add_*`,
    `htn_primitive_add_*`, `htn_method_add_*`, `htn_domain_last_error*`, freezing by the first state
    or planner) with a builder and an immutable domain, made roots `htn_task_ref`s, and added stable
    IDs, task queries, validation and `htn_state_find_key`. The ABI has 221 functions (178 in ABI 7, 153 in ABI 6, 142 in ABI 5, 126 in ABI 4):
    - stable IDs: `htn_stable_id_from_name`, `htn_stable_id_qualify`;
    - builder: `htn_builder_create` (name, optional ID; NULL for a blank name), `_destroy`,
      `_intern_key`, `_intern_string`, `_add_constraint`, `_add_constraint_callback`,
      `_add_effect_set`, `_add_effect_set_callback` (definitions added as a C# library adds them,
      returning library ids), `_new_constraint`, `_new_constraint_callback`, `_new_effect_set`,
      `_new_effect_set_callback` (objects), `_register_constraint`, `_register_effect_set`,
      `_include`, `_compound`, `_behavior`, `_method`, `_condition`, `_condition_named`,
      `_invariant`, `_invariant_named`, `_action`, `_use_primitive`, `_call`, `_do`,
      `_primitive_condition`, `_primitive_condition_named`, `_effect`, `_effect_named`, `_build`,
      `_problem_count`, `_problem_utf8`, `_last_error`, `_last_error_message`;
    - domain: `htn_domain_destroy`, `_id_utf8`, `_name_utf8`, `_key_count`, `_key_utf8`, `_find_key`,
      `_string_count`, `_string_utf8`;
    - libraries (read-only): `htn_domain_constraint_count`, `_find_constraint`, `_get_constraint`,
      `htn_constraint_info` (`htn_group_info`), `_name_utf8`, `_origin_utf8`, `_condition`,
      `_condition_text_utf8`, and the same eight for effect sets (`htn_domain_effect_set_count`, ...,
      `htn_effect_set_effect`, `_effect_text_utf8`);
    - tasks (read-only): `htn_domain_compound_count`, `_primitive_count`, `_method_count`,
      `_find_compound`, `_find_primitive`, `_find_method`, `htn_compound_info`, `_id_utf8`,
      `_name_utf8`, `_method`, `htn_method_info`, `_id_utf8`, `_name_utf8`, `_precondition`,
      `_invariant`, `_subtask`, `htn_primitive_info`, `_id_utf8`, `_name_utf8`, `_action_id_utf8`,
      `_precondition`, `_effect_set`;
    - validation: `htn_domain_validate`, `htn_report_destroy`, `_count`, `_issue`, `_code_utf8`,
      `_element_id_utf8`, `_message_utf8`;
    - state: `htn_state_create`, `_copy`, `_destroy`, `_set`, `_set_string` (interns the text),
      `_get`, `_find_key`, `_count`, `_version`, `_intern_string`, `_string_utf8`, `_begin_trial`
      (returns an `int64` trial id, never 0), `_commit_trial`, `_close_trial`, `_trial_open`,
      `_trial_depth`, `_compare` and `_apply` (Compare and Apply of one value pair, the adapter's
      parity entry points; failures land in the state's last error), `_value_text_utf8`,
      `_text_utf8`, `_last_error`, `_last_error_message`;
    - evaluation on a state: `htn_constraints_satisfied`, `htn_constraints_find_unsatisfied`
      (`htn_unsatisfied` entries), `htn_constraints_find_unsatisfied_keys`,
      `htn_unsatisfied_text_utf8`, `htn_effect_set_apply`;
    - planner: `htn_planner_create`, `_destroy`, `htn_plan`, `htn_planner_tasks` (primitive
      indices), `_records`, `_candidates`, `_planned_roots`, `_state`, `_subscribe`, `_unsubscribe`,
      `_last_error`, `_last_error_message`;
    - executable plans and validation (ABI 7): the 25 functions above;
    - actions, agents, channels and queues (ABI 8): the 43 functions above;
    - planning cost (ABI 6): `htn_cost_recorder_create`, `_destroy`, `_attach`, `_detach`, `_reset`,
      `_snapshot`, `htn_planning_cost_text_utf8`;
    - strategies (ABI 5): `htn_strategy_create_depth_first`, `_create_random` (seed),
      `_create_declared_heuristic`, `_create_callback` (name, `htn_strategy_fn`, user), `_destroy`,
      `htn_strategy_order`, `_last_draws`, `_last_scores`, `_last_error`, `_last_error_message`, and
      `htn_heuristic_add_constant`, `_add_key`, `_add_callback` (`htn_score_fn`, user),
      `_scored_count`, `_scored_id_utf8`, `_find_unknown_method_ids`; and `htn_abi_version`.
21a. A strategy handle (`htn_strategy`) holds one core strategy and its last error. `htn_strategy_order`
    takes the domain, a state of it, the compound, `count` feasible method indices (port order), the
    depth, the call context and an output buffer of `count` entries; failures land in the handle's
    last error (`htn_error.element` the method of a score failure or the compound of a callback
    strategy failure). `htn_strategy_last_draws` (random only) and `htn_strategy_last_scores`
    (declared heuristic only; `HTN_ERR_ARGUMENT` for another kind) copy the diagnostics with the
    full count, `HTN_ERR_CAPACITY` when the buffer is smaller. Scores are added after creating a
    declared heuristic (the C# dictionary, entry by entry). `htn_heuristic_find_unknown_method_ids`
    writes the IDs sorted ordinally, each NUL-terminated, back to back: `*out_length` is the byte
    count with every terminator, `*out_count` the number of IDs, and nothing is written when the
    buffer is smaller (`HTN_ERR_CAPACITY`).

21b. A planner handle (`htn_planner`) holds the core planner, its subscriptions and the buffers of the
    payload views. `htn_planner_subscribe(planner, kind, fn, user, &id)` adds a handler to
    `HTN_EVENT_PLAN_BUILT`, `_PLAN_DECIDED` or `_TRACE_RECORDED` (ids never 0); the handler receives a
    view (`htn_planning_stats`, `htn_plan_decision` with `htn_record`s and the candidate pool, or
    `htn_trace_entry` with `htn_infeasible`s, `htn_unsatisfied` conditions and the simulated state),
    valid only during the call, and the plan call's context. `htn_planner_unsubscribe` removes one; a
    no-op for an id that is gone. `htn_planner_state` returns the simulated state after the last plan
    (read-only, valid until the next plan or destruction), from which an adapter reads the final
    state. A cost recorder handle holds the core recorder and its attachments
    (`htn_cost_recorder_attach` returns an id for `htn_cost_recorder_detach`); destroying it detaches
    it, and a planner may be destroyed before it. `htn_planning_cost_text_utf8` formats any
    `htn_planning_cost` (its `replans` is derived, not read).

21c. An executable plan handle (`htn_executable_plan`) holds one `htn::ExecutablePlan` value and its last
    error: `htn_executable_plan_create(domain)` is the empty plan of the domain,
    `htn_executable_plan_assign` replaces it with caller lists (tasks, `htn_record`s with absolute spans,
    the candidate pool) and `htn_executable_plan_assign_planner` with a planner's last plan (C#
    `FromResult`), both at cursor 0 and leaving the plan unchanged on an error;
    `htn_executable_plan_start_current` and `htn_executable_plan_advance` move the handle's cursor
    (`HTN_ERR_INVALID_OPERATION`, `The plan has no current task.`, on a complete plan), and
    `htn_executable_plan_copy` gives another handle on the same value, sharing the arrays, so an adapter
    keeps immutable plan values as handles. `htn_executable_plan_cursor` copies the counts and the cursor
    (`htn_plan_cursor`), `htn_executable_plan_remaining_records` the remaining records with rebased spans
    (their candidate slices index the plan's pool) and an opened flag each, `htn_executable_plan_is_opened`
    answers for any span. A validation handle (`htn_validation`) holds an `htn::PlanValidation` (the
    outcome and every buffer the walk reuses) and its last error: `htn_validate_plan` validates a plan of
    the same domain and `htn_validate_remaining` remaining tasks with `htn_record`s rebased on them and an
    opened flag each (candidates ignored), from a copy of the state; both return `HTN_OK` whether or not a
    violation was found. `htn_validation_violation` returns 1 and the `htn_violation` (kind, position,
    replan target, method, task and the two report lengths) or 0, `htn_validation_conditions` and
    `htn_validation_keys` copy the report (String actuals are ids of `htn_validation_state`, the simulated
    state reaching the violation, read-only until the next validation). A warm validation handle validates
    without allocating (`Capi_ValidatePlan_WarmedUp_DoesNotAllocate`).

21d. An actions handle (`htn_actions`) holds an `htn::ActionRegistry` whose callbacks forward each call
    (`htn_action_call`: phase, primitive, action index, terminal status, tick index) to the C function
    given with `htn_actions_add` and its `user`, with the agent's call context; a Tick call writes the
    status. An agent handle (`htn_agent`) holds the core agent, three `htn_validation` handles the agent
    validates into (so a tick result's or plan change's `violation` is read with
    `htn_validation_violation`, `_conditions`, `_keys` and `_state`), the two plan handles of the
    plan-change payload, and its subscriptions. `htn_agent_create` takes the id, planner, actions,
    blackboard, roots, `htn_agent_options` (stall limit, validation mode, a goal evaluated on the
    blackboard as free logic through `htn_check_fn`, the queue, the authority function) and the call
    context, and on failure writes the error and the core message to caller buffers. `htn_agent_result`
    copies the view of the last tick (task, status, trigger, aborted task, stop reason, flags, planned and
    remaining tasks, message, violation), valid until the next tick. A handler of an agent event that
    returns a negative value stops the tick after it with `HTN_ERR_CALLBACK`, as a frame handler stops
    `htn_queue_process_frame` and a fact handler stops `htn_channel_raise`. `htn_queue_failed_agent` names
    the agent whose planning failed in the last frame, so an adapter rethrows from that agent's sink. A
    queue may be destroyed before its agents (they plan immediately afterwards), a channel before its
    listeners.

### Callbacks

22. A free-logic constraint is `htn_check_fn(const htn_state* state, void* user, void* context)`: it
    returns 1 when the constraint holds, 0 when not, and a negative value to abort the call with
    `HTN_ERR_CALLBACK` (the value in `htn_error.a`, the constraint in `htn_error.group`, the method or
    primitive in `htn_error.element` when planning). It reads `state` (the planner's simulated state or
    the evaluated state) through `htn_state_get`, a read-only view valid only during the call; a
    change of the state's version during the call is `HTN_ERR_INVALID_OPERATION` with the C# core's
    message. A free-logic effect set is `htn_apply_fn(htn_state* state, void* user, void* context)`:
    it writes through `htn_state_set` and `htn_state_set_string` only, a write handle valid only
    during the call, so an open trial undoes its writes; it returns 0, or a negative value
    (`HTN_ERR_CALLBACK`); a change of the trial depth is `HTN_ERR_INVALID_OPERATION`. Both receive the
    `user` pointer given at registration and the `context` given to the plan, evaluation or
    application call, and must not unwind: an engine exception never crosses them. Since ABI 5 a
    method score is `htn_score_fn(const htn_state* state, void* user, void* context, double*
    out_score)` (0, or a negative value for `HTN_ERR_CALLBACK`) and a strategy written in an engine's
    language is `htn_strategy_fn(const htn_domain* domain, const htn_state* state, int32_t compound,
    const int32_t* feasible, int32_t count, int32_t depth, int32_t* out_order, void* user, void*
    context)` (since ABI 6 a planner event handler is `htn_event_fn(int32_t kind, const void* payload,
    void* user, void* context)`, returning 0 or a negative value that aborts the plan call with
    `HTN_ERR_CALLBACK`): a strategy writes up to `count` method indices and returns the length of its order (a length
    other than `count`, or an order that is not a permutation, is `HTN_ERR_METHOD_ORDERING` with the
    C# planner's message), or a negative value (`HTN_ERR_CALLBACK`, the value in `htn_error.a`). Both
    must only read `state`.
23. The C# adapter registers one static entry point per callback kind (`FreeLogicCallbacks.Check`
    and `.Apply`, `[MonoPInvokeCallback]`), with a `GCHandle` to the managed registration as `user`,
    freed with the last domain that uses it (an including domain keeps the registrations of the
    domains it included alive). An entry point catches every exception, stores it in the sink of the
    planner or state that made the call (reached through `context`) and returns -1; after the native
    call returns, `NativePlanner.Plan` and the `NativeWorldState` evaluation methods rethrow that same
    exception object with its original stack. The effect entry point hands the managed logic a
    `NativeStateWriter` bound to a per-registration call scope, so a writer kept after its call
    throws `InvalidOperationException` instead of touching freed native memory. Scores and strategies
    have their own entry points (`StrategyCallbacks.Score` and `.Order`, ABI 5), with a `GCHandle` to
    the registration freed when the strategy is disposed; the sink of the ordering call also names
    its domain, and the managed score or strategy gets an `IReadOnlyWorldState` view of the native
    state that throws `InvalidOperationException` after the call. `NativeStrategy.OrderMethods`
    rethrows a caught exception the same way. Planner events (ABI 6) have one entry point,
    `PlannerEventCallbacks.Raise`, with a `GCHandle` to the planner's event bridge as `user`; it
    converts the payload, raises the C# event, and on an exception stores it in the plan call's sink
    and returns -1, so the native call fails with `HTN_ERR_CALLBACK` and the adapter rethrows it.
    During a `NativeCorePlanner` call the sink also holds the C# input state, which the views given to
    bridged strategies and scores read for keys the native domain does not know.

### C# adapter

24. `HtnGraph.Native` references `HtnGraph.Runtime` (for `WorldValue`, the operators and the core's
    exception types) and `UnityEngine` (for `AOT.MonoPInvokeCallbackAttribute`). Public types:
    `HtnNative` (the P/Invoke bindings, PascalCase names with the C entry points), the blittable
    mirrors `HtnNativeValue`, `HtnNativeRecord`, `HtnNativeError`, `HtnNativeCondition`,
    `HtnNativeEffect`, `HtnNativeUnsatisfied`, `HtnNativeGroupInfo`, `HtnNativeTaskRef`,
    `HtnNativeCompoundSummary`, `HtnNativeMethodSummary`, `HtnNativePrimitiveSummary`,
    `HtnNativeIssue`, the enum `HtnNativeStatus`, the wrappers `NativeDomain`, `NativeWorldState`,
    `NativePlanner`, `NativeStateView`, `NativeStateWriter`, `NativeTrialScope`,
    `NativeDecomposition`, `NativeConditionListBuilder`, `NativeEffectListBuilder`,
    `NativeConstraint`, `NativeEffectSet`, `NativeUnsatisfiedCondition`, `NativeTaskRef`,
    `NativeCompound`, `NativeMethod`, `NativePrimitive`, the builders `NativeDomainBuilder`,
    `NativeCompoundBuilder`, `NativeMethodBuilder` and `NativePrimitiveBuilder`, the strategies
    `NativeStrategy`, `NativeDepthFirstStrategy`, `NativeRandomStrategy`,
    `NativeDeclaredHeuristicStrategy` and `NativeStrategyBridge` with `NativeMethodScore`,
    `NativeMethodScoreKind` and `NativeMethodScores` (ABI 5, [planning](planning.md) Native engine
    note), and since ABI 6 `NativeCorePlanner` (the C# `Planner` API over the native planner),
    `NativePlanningCostRecorder` and the blittable mirrors `HtnNativePlanningStats`,
    `HtnNativePlanDecision`, `HtnNativeTraceEntry`, `HtnNativeInfeasible` and `HtnNativePlanningCost`, since ABI 7
    `NativeExecutablePlan`, `NativePlanValidator`, `NativePlanValidation`, `NativePlanViolation`,
    `NativeCorePlanValidator` and the blittable mirrors `HtnNativePlanCursor` and `HtnNativeViolation`, and the free-logic bases `NativeConstraintBase` and `NativeEffectBase` (equal as `ConstraintBase` and `EffectBase`
    are: same type and `Name`, and `Type`). The domain, builder, state and planner wrappers are
    `IDisposable`, as are the strategies; a domain refuses to dispose while one of its states or
    planners is alive.
25. The adapter translates codes into the C# core's exceptions (Errors below) and uses the core
    message as the exception message, so callers of the C# core and of the native core see the same
    contract; it builds the text only of the failures the core leaves unworded. `NativeDomain`
    interns String literals (`InternString`, and every String passed to the Add methods);
    `NativeWorldState` writes and reads Strings, opens trials (`BeginTrial` returns the
    `NativeTrialScope` struct, which mirrors `TrialScope`), copies (`Copy`), counts (`Count`,
    `Version`, `TrialDepth`), formats (`ToString`, `FormatValue`) and runs Compare and Apply in the
    native core (`Compare`, `Apply`; an operator outside the enum throws
    `ArgumentOutOfRangeException` before the native call, as the C# core does). Reading a String
    allocates its managed text. Constraints and effect sets mirror the C# forms: `AddConstraint(name,
    define)` and `AddEffectSet(name, type, define)` (`Named`, with builders keyed by name that intern
    keys and String literals), `AddCustomConstraint` and `AddCustomEffectSet` (`Custom`, capturing the
    caller's file and line), `AddConstraintClass` and `AddEffectSetClass` (`FromClass`, reading `Name`
    and `Type` once), each added as a C# `ConstraintLibrary` adds it and returning its final library
    id; `TryGetConstraint`, `GetConstraint`, `ConstraintAt` (and the effect set equivalents) read the
    libraries back, conditions and effects as C# core objects and texts from the native core.
    `NativeWorldState.IsSatisfied`, `AreSatisfied`, `FindUnsatisfied`, `FindUnsatisfiedKeys` and
    `ApplyEffectSet` mirror `Constraint`, `ConstraintEvaluation` and `EffectSet.Apply`. A
    `NativeDomain` is a builder until `Build()`; reading its libraries or tasks, or creating a state
    or planner, builds it first (`new NativeDomain()` is named "Domain"). `InternKey` returns the id
    of a known key also after building; after building, keys and literals are read back from the
    native domain, so those of included domains are known too.
25a. `NativeDomainBuilder` mirrors `DomainBuilder` call for call (`AddConstraint`, `AddConstraints`,
    `AddEffectSet`, `AddEffectSets`, `Compound`, `Include`, `Build`; `NativeCompoundBuilder.Behavior`,
    `Method`, `End`; `NativeMethodBuilder.Condition`, `Invariant`, `Action`, `UsePrimitive`, `Call`,
    `End`; `NativePrimitiveBuilder.Do`, `Condition`, `Effect`, `End`) with the same checks in the same
    order, the same exceptions and messages (`DomainDefinitionException` with every problem,
    `ArgumentException` with the C# parameter name, `InvalidOperationException` for misuse).
    Constraints and effect sets are C# core data objects (`Constraint.Named`, `EffectSet.Named`; one
    native object per C# object, so object identity is kept), inline definitions over
    `NativeConditionListBuilder` and `NativeEffectListBuilder`, names, the native free-logic classes,
    or functions (`AddCustomConstraint`, `AddCustomEffectSet`, the forms of `Constraint.Custom` and
    `EffectSet.Custom`); C# free logic (a `Func<IReadOnlyWorldState, bool>`) cannot run in the native
    core and is refused (`NotSupportedException`). Equal free logic (the same delegate, or equal
    class instances) shares one registration, so the native core sees it as equal, as the C# core
    does. `NativeDomain.CompoundAt`, `MethodAt`, `PrimitiveAt`, `TryGetCompound`, `TryGetMethod`,
    `TryGetPrimitive`, `CompoundId`, `MethodId` and `PrimitiveId` read the tasks, and
    `Validate(registeredActionIds)` returns the C# core's `ValidationReport`. `NativePlanner.Plan`
    takes `NativeTaskRef` roots; `NativeStateView.TryGet(string, ...)` reads a key by name.
    `NativeDomainBuilder.BuildFrom(Domain)` (ABI 6) builds the native counterpart of a C# core domain
    (every compound with its methods, conditions and subtasks, each primitive at its first use) and
    `NativeDomain.TryGetKey` looks a key up without interning it.
25b. `NativePlanner(NativeDomain, NativeStrategy, maxDepth)` (ABI 6) plans with a native strategy
    (null for depth-first) and reads each record's candidates and failed count. `NativeCorePlanner`
    offers the C# planner's API (`Plan` returning `PlanningResult`, `PlanBuilt`, `PlanDecided`,
    `TraceRecorded`) over it, with the rules of [planning](planning.md) ("Unity adapter"): the event
    bridge subscribes a native event only while its C# event has subscribers, checked at the start
    of each call, and `PlanDecided` is raised from the returned result. `HtnGraph.Runtime` grants
    `HtnGraph.Native` its internals (the `PlanningResult` and `PlanningTraceEntry` factories). The C#
    planner inside `HtnAgent` is not replaced yet (#68).
25c. `NativeExecutablePlan` (ABI 7) is the C# `ExecutablePlan` API on native indices over one
    `htn_executable_plan` handle: `new NativeExecutablePlan(domain)` is the empty plan,
    `new NativeExecutablePlan(domain, tasks, decompositions)` and `FromPlanner(NativePlanner)` make one at
    cursor 0, and `Advance` and `StartCurrent` copy the handle and move the copy's cursor, so every value
    is immutable and shares the native arrays; each owns its handle (`IDisposable`).
    `RemainingDecompositions` reads the native remaining records (`NativeDecomposition.Opened`, added for
    them). `NativePlanValidator` holds one `htn_validation` and validates a `NativeExecutablePlan` or
    remaining parts against a `NativeWorldState` into `NativePlanValidation` and `NativePlanViolation`
    (native indices; the failed conditions as `NativeUnsatisfiedCondition`s, the keys by name, the state as
    a C# core `WorldState`). `NativeCorePlanValidator` is the C# `PlanValidator` API over them: the C#
    domain mirrored with `NativeDomainBuilder.BuildFrom` (or a native domain given), tasks, methods and
    compounds matched by ID, an `ExecutablePlan` turned into a native plan at the same cursor
    (`ToNative`), the input's entries copied for the keys the native domain knows, and the outcome
    mapped back to the C# objects (the violation's state is the input's copy with the native values
    written over it, as for the planner's final state). The error of a record beyond the tasks is the C#
    `ArgumentOutOfRangeException` (`decompositions` or `remainingDecompositions`). The C# validator inside
    `HtnAgent` is not replaced yet (#68).

### Linux binaries

26. Every Linux binary of the core (the Unity plugin now; the Python wheels and any other prebuilt
    later) is built in the `manylinux_2_28` x86_64 container (AlmaLinux 8, glibc 2.28, a GCC
    toolset with C++20), with libstdc++ and libgcc linked statically. It then needs glibc 2.28 or
    newer and nothing else from the system, which covers the Steam Linux Runtime 3.0 "sniper"
    (glibc 2.31; Linux games on Steam and the Steam Deck), Ubuntu 20.04+, Debian 11+ and RHEL 8+.
    The image is pinned by digest, in `native/tools/build_linux_release.sh` and in CI. Unreal does
    not use it: UBT compiles the sources with its own toolchain.
27. `native/tools/check_glibc.py <binary>... --max <x.y>` (Python 3, standard library; reads
    `readelf -d --dyn-syms -W` in the C locale) fails when an undefined symbol needs a
    `GLIBC_x.y` above the maximum (a non-numeric version such as `GLIBC_PRIVATE` counts as above),
    or when the binary needs a shared library other than `libc.so.6`, `libm.so.6`, `libdl.so.2`,
    `libpthread.so.0`, `librt.so.1` and the dynamic loader (`ld-linux*.so.*`). CI checks the binary
    it builds and the committed plugin with `--max 2.28`; the `native-glibc` pre-commit hook checks a
    staged `Plugins/Linux/**/*.so`.

## Errors

| Code | Value | Meaning | Adapter throws |
|---|---|---|---|
| `HTN_ERR_ARGUMENT` | -1 | null handle, id out of range, invalid operator, kind or String id, repeated entry key (`Duplicate world state key '<key>'`); for conditions, effects, constraints and effect sets the C# core's argument errors with `htn_error.argument`: `Invalid condition operator`, `Invalid effect operator`, `Invalid effect type`, `Source line must not be negative`, `Constraint name must not be empty`, `Effect set name must not be empty`, `Constraint class '<type>' has an empty Name`, `Effect set class '<type>' has an empty Name`, `Operator '=' does not use a Default (key '<key>').`, `Operator '<op>' on key '<key>' would divide by zero.`, `Duplicate constraint name '<name>'`, `Duplicate effect set name '<name>'`; for the builder `Name must not be blank` and an unknown declaration index or object id (`HTN_ARG_ELEMENT`); for stable IDs `Cannot derive a stable ID from the name '<name>'`, `Invalid qualifier '<prefix>': expected a task ID`, `Invalid ID '<id>': expected a task ID or a method ID`; for strategies (ABI 5) `The score key must not be blank` (`HTN_ARG_SCORE_KEY`), `Score of method '<id>' is null.` and `Method '<id>' already has a score` (`HTN_ARG_SCORES`), and an unworded one for a compound or method index outside the domain, a state of another domain or a diagnostics call on another kind of strategy | `ArgumentException` with the core message and the C# parameter name (`name`, `value`, `defaultValue`, `logic`, `constraints`, `effectSets`, `constraintName`, `effectSetName`, `nameOrId`, `compoundNameOrId`, `actionId`, `prefix`, `id`, `key`, `scores`), or `ArgumentOutOfRangeException` with the parameter and the value (`op`, `type`, `sourceLine`); also `ArgumentOutOfRangeException` for an unknown key in `NativeWorldState.Set` or `NativeStateWriter.Set`, an operator outside the enum in `Compare`/`Apply`, or a depth limit outside `[1, 1024]` |
| `HTN_ERR_CAPACITY` | -2 | caller buffer too small | handled inside the adapter (buffer grows) |
| `HTN_ERR_INVALID_ID` | -3 | not returned since ABI 4 (an invalid ID is a build problem) | — |
| `HTN_ERR_DUPLICATE_ID` | -4 | not returned since ABI 4 (a duplicate ID is a build problem) | — |
| `HTN_ERR_TYPE` | -5 | operator on a kind it does not accept, or a power with no real result; a condition or effect created with a kind its operator rejects | `WorldValueException` with the core message: `Operator '<op>' requires numeric values. Got <Kind> and <Kind>.`, `Operator 'not' requires a Bool value. Got <Kind>.` or `Operator '**' has no real result for base <a> and exponent <b>.`, or for a key score `Score key '<key>' holds <Kind>; expected Int or Float.`, prefixed with `Condition '<condition>': ` or `Effect '<effect>': ` when a condition or effect evaluates it; at creation `Operator '<op>' requires a numeric expected value for key '<key>'. Got <Kind>.`, `Operator '<op>' requires a numeric value for key '<key>'. Got <Kind>.` or `Operator 'not' requires a Bool default for key '<key>'. Got <Kind>.` |
| `HTN_ERR_MISSING_KEY` | -6 | an effect other than Set on a missing key without a default; since ABI 5 a key score on a missing key (`htn_error.op_kind` `HTN_OP_NONE`, `htn_error.key` the key or -1 when the domain does not know it) | `MissingWorldKeyException(key, op)`, whose message equals the core's: `Cannot apply operator '<op>' to missing world state key '<key>' without a Default.`; for a score `KeyNotFoundException` with the core message `Score key '<key>' is missing from the world state.` |
| `HTN_ERR_OVERFLOW` | -7 | Int result outside 64 bits, or a Float power overflows | `OverflowException` with the core message: `Operator '<op>' overflows a 64-bit integer: <a> <op> <b>.` or `Operator '**' overflows a double: <a> ** <b>.` |
| `HTN_ERR_CALLBACK` | -8 | free logic returned a negative value | the exception the managed logic threw, unchanged; otherwise (a raw callback) `InvalidOperationException`: `Free-logic constraint '<name>' failed with code <n>.` or `Free-logic effect set '<name>' failed with code <n>.` |
| `HTN_ERR_OUT_OF_MEMORY` | -9 | allocation failed | `OutOfMemoryException` |
| `HTN_ERR_FROZEN` | -10 | a builder call after `htn_builder_build` (the core words it: `The builder has already built its domain`) | `InvalidOperationException`: `The builder has already built its domain` |
| `HTN_ERR_UNSUPPORTED` | -11 | reserved for features not in the core; no current call returns it (the skeleton used it for effect operators beyond Subtract) | `NotSupportedException` |
| `HTN_ERR_REENTRANT` | -12 | plan call from inside the same planner's plan call; ordering call from inside the same strategy's ordering call (the core words that one: `Strategy '<name>' is not reentrant.`) | `InvalidOperationException`: `Planner.Plan is not reentrant.`, or the core message |
| `HTN_ERR_DIVIDE_BY_ZERO` | -13 | divide, modulo or floor-divide by zero, zero to a negative power | `DivideByZeroException` with the core message: `Cannot divide by zero`, `Cannot modulo by zero`, `Cannot floor-divide by zero` or `Cannot raise zero to a negative power` |
| `HTN_ERR_INVALID_OPERATION` | -14 | a second action bound to a primitive; committing a closed trial, closing a trial while a later one is open; free logic that changed the state it must only read, or the trial depth | `InvalidOperationException` with the core message: `Primitive '<name>' already has an action`, `The trial is not open`, `Trials must be disposed in reverse order of creation`, `Free-logic constraint '<name>' (<origin>) changed the world state; constraints must only read it.` or `Free-logic effect set '<name>' (<origin>) changed the trial depth from <before> to <after>; effects must not open or close trials.`; since ABI 5 a NaN score: `Score of method '<id>' is NaN.` |
| `HTN_ERR_NOT_FOUND` | -15 | no constraint or effect set has the name | `KeyNotFoundException` with the core message: `No constraint named '<name>'` or `No effect set named '<name>'` |
| `HTN_ERR_DEFINITION` | -16 | a build with problems ([domain](domain.md) rules 12 and 19 to 30), listed by `htn_builder_problem_count` and `htn_builder_problem_utf8` in order; the builder's last error message is the formatted text | `DomainDefinitionException` with the problems (its message `Domain definition is invalid:` and one `- <problem>` line each) |
| `HTN_ERR_UNKNOWN_TASK_TYPE` | -18 | a root with index -1 reached by the planner (ABI 6); `htn_planner_planned_roots` is its position | `UnknownTaskTypeException` for that root (`NativeCorePlanner`), or `ArgumentException` naming the root position (`NativePlanner`) |
| `HTN_ERR_METHOD_ORDERING` | -17 | a callback strategy's order is not a permutation of the feasible methods (ABI 5; `htn_error.element` the compound) | `MethodOrderingException` with the core message, the C# planner's: `Strategy <name> returned an invalid order for task '<id>': expected a permutation of [<ids>], got [<ids>].` |

Messages in the table are the C# core's own: the core formats those of world values, the world state,
missing keys, conditions, effects, constraints, effect sets, libraries and free logic (numbers as the
C# core prints them, [world](world.md) Native engine note), the adapter builds the others;
`Tests/EditMode/Native/` compares them with the C# core's (`WorldValueParityTests` for every worked
example of [world](world.md) rules 8 and 12 to 17, `ConditionEffectParityTests` for the worked
examples of [conditions](conditions.md) and [effects](effects.md), `StrategyParityTests` for those of
[planning](planning.md) rules 1 to 10 and 30 to 36).

Build tools (exit code 1 each):

- `build_linux_release.sh` without podman or docker: `build_linux_release.sh: podman or docker not found`.
- `check_glibc.py`, one line per problem: `<binary>: GLIBC_<x.y> required by <symbol> exceeds <max>`
  and `<binary>: unexpected dependency <soname>`; without `readelf`: `check_glibc.py: readelf not found`.

## Divergences

None from the spec, and none from the C# core for world values, the world state, conditions,
constraints, effects, effect sets, the domain model, its builder and its validator (the inherited
D-C1-1 to D-C1-5, D-C3-1, D-C3-2, D-C4-1 to D-C4-4, D-C5-1 to D-C5-5, D-C7-1, D-C24-1 and D-C24-2
apply), and none for the strategies (D-C9-1 to D-C9-4 and D-C11-1 to D-C11-3 apply; the random
strategy reproduces the C# core's generator, so D-C9-2 holds for every engine alike). None for the
planner, its records, events, trace and cost (#65: D-C10-* and D-C12-* of #16 and #18 apply as in the C#
core; the native duration comes from the core's steady clock, a measurement, not a behavior). The core
still lacks features the C# core has (lambda actions, partial replanning and the replan policies, the
cost-ordered strategy and branch and bound); they arrive with #74 and #73. None for the agent, its actions,
shared facts, the planning queue and authority (#68: the divergences of #21 to #24 apply as in the C#
core; a native blackboard holds only the keys its domain interned, so an adapter whose engine blackboard
holds other keys counts their writes as changes with `htn_agent_note_external_change` and keeps such facts
on its side, and the queue's default clock is the core's steady clock, a measurement).
None for the executable plan and its validation (#66: D-C13-1, D-C13-2 and D-C14-1 to D-C14-3 of #19 and
#20 apply as in the C# core; the native core keeps the simulated state as the violation's snapshot, since
nothing writes it after the first violation). `StableId.FromName` uses Unicode 16.0 decomposition data where the C# core uses its
runtime's ([domain](domain.md) Native engine note). The Float text of rare doubles can differ from the C# core's on
Mono, whose own formatting is not correctly rounded ([world](world.md) Native engine note); values
never differ.

## Engine notes

### Unity

**Layout.** The adapter is `Runtime/Native/` (`HtnGraph.Native`), its tests
`Tests/EditMode/Native/` (the test assembly references `HtnGraph.Native` and allows unsafe code for
the function-pointer test). The binaries are package plugins, rebuilt with
`native/tools/build_unity_plugins.sh <Unity editor folder> [build folder]`:

| File | Import settings |
|---|---|
| `Plugins/Linux/x86_64/libhtncore.so` | Editor (Linux, x86_64) and Standalone Linux64 (x86_64) only |
| `Plugins/Android/arm64-v8a/libhtncore.so` | Android only, CPU ARM64 (Unity marks it `Is16KbAligned`) |
| `Plugins/WebGL/libhtncore.a` | WebGL only |

`HtnNative` imports `"htncore"`, or `"__Internal"` when `UNITY_WEBGL` or `UNITY_IOS` is defined
outside the editor (statically linked plugins). Android loads `libhtncore.so` from the APK, so it
uses `"htncore"`.

**Callback attributes** (Unity 6000.6.2f1):

- `[MonoPInvokeCallback]` on a static method, passed as `Marshal.GetFunctionPointerForDelegate` of a
  delegate kept in a static field: works on Mono (editor) and IL2CPP (WebGL build). The adapter uses
  it, because it is Unity's documented form and needs no unsafe code.
- `[UnmanagedCallersOnly]` with a `delegate* unmanaged[Cdecl]` pointer: Unity's class libraries do
  not contain the attribute, but declaring
  `System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute` in the calling assembly is enough.
  On Mono it compiles and runs, also when native code calls it from a thread Mono never saw
  (the callback allocated, forced a GC and threw and caught an exception there), so Mono generates
  the native-to-managed wrapper. On IL2CPP the WebGL build compiles such a method as a native entry
  point: in the development `.wasm` it takes the three C arguments with no hidden `MethodInfo*`,
  attaches the thread (`ScopedThreadAttacher`) and sits in the indirect-call table, exactly like the
  `ReversePInvokeWrapper_FreeLogicCallbacks_Check` that IL2CPP generates for the
  `[MonoPInvokeCallback]` method. Kept as an option for later (no delegate; needs unsafe code and
  the self-declared attribute), not used by the adapter.

**Platform matrix** (Linux host, Arch, gcc 16, clang 23, Unity 6000.6.2f1 with Linux Mono, WebGL
and Android modules; the Linux binary built in the manylinux_2_28 container with gcc 14.2.1):

| Platform | Binary and toolchain | Status |
|---|---|---|
| Linux x86_64 editor, Mono | `libhtncore.so` (Linux x86_64: glibc ≥ 2.28, built in manylinux_2_28; gcc-toolset-14, Release, static libstdc++ and libgcc, stripped, about 895 KB with ABI 7 (867 KB with ABI 6, 799 KB with ABI 5, 735 KB with ABI 4, 483 KB with ABI 3, 375 KB with ABI 2, about 180 KB before #60, see Binary size); highest symbol version `GLIBC_2.17`; needs only `libc.so.6`, `libm.so.6` and the loader) | verified with the ABI 7 binary of #66: 761 EditMode tests in `HtnGraph.Tests.Native` (152 of them `ValidationParityTests`) and 15 `ValidationFixtureParityTests` in the conformance assembly compare the native executable plan and validation with the C# core; the full EditMode suite passes (2243 tests, no compiler warning). Verified with the ABI 6 binary of #65: 609 EditMode tests in `HtnGraph.Tests.Native` (212 of them `PlannerParityTests`) and 52 `PlannerFixtureParityTests` in the conformance assembly plan through `NativeCorePlanner` and compare plans, records, candidates, failed methods, stats, trace, cost and event sequences with the C# planner; the full EditMode suite passes (2076 tests, no compiler warning). The ABI 5 binary was verified in #64: 397 EditMode tests (`HtnGraph.Tests.Native`, 61 of them `StrategyParityTests`, 11 `NativeStrategyTests`) order methods with the native strategies and the bridge and compare orders, draws (with Mono's `System.Random`), scores and exceptions with the C# core; the full EditMode suite passes (1812 tests). The ABI 4 binary was verified in #62: 325 EditMode tests (`HtnGraph.Tests.Native`, 78 of them `DomainParityTests`) build fixture 01 with the native builder and plan it, and compare domains, builder problems, argument errors and validation reports with the C# core; the full EditMode suite passes (1740 tests). The ABI 3 binary was verified in #61: 246 EditMode tests (`HtnGraph.Tests.Native`, 86 of them `WorldValueParityTests`, 101 `ConditionEffectParityTests`) plan fixture 01 over constraints and effect sets, run free-logic constraints and effect sets, compare values, strings, trials, constraint and effect results, reports and messages with the C# core; the full EditMode suite passes (1661 tests). The ABI 2 binary was verified the same way in #60 (132 native tests, 1547 in all), the ABI 1 binary in #146 and #152 |
| WebGL, IL2CPP | `libhtncore.a` (about 715 KB with ABI 7; 685 KB with ABI 6, 533 KB with ABI 5, 478 KB with ABI 4, 186 KB with ABI 3, 105 KB with ABI 2, 58 KB before), the Emscripten 4.0.20 bundled in `WebGLSupport/BuildTools/Emscripten`, `-fno-exceptions` | ABI 7 archive rebuilt with the same toolchain in #66 (warnings as errors; it defines the 178 `htn_*` functions); the ABI 6 archive was rebuilt in #65 (153 functions); the ABI 5 archive was in #64, as the ABI 4 archive was in #62 and the ABI 3 and ABI 2 archives were in #61 and #60; the player was not rebuilt then. ABI 1 (#146): build verified: IL2CPP and Emscripten link the archive (development player, 24 `htn_*` functions and both callback entry points in the `.wasm`); run verified in a browser (Chromium-based built-in browser): the proof logs `HTN native proof OK` with `matchesFixture=True freeLogicCalls=1 unmanagedCallersOnly=True` |
| Linux player, IL2CPP | same `.so` | not verified: the installed Linux module has only Mono variations |
| Linux player, Mono | same `.so` | ABI 7 binary (#66), ABI 6 binary (#65), ABI 5 binary (#64) and ABI 4 binary (#62) verified inside Steam Linux Runtime sniper the same way: the proof builds fixture 01 with `NativeDomainBuilder`, plans it and logs the line below. ABI 1 binary (#152) verified inside Steam Linux Runtime sniper: the development player built by `NativeProofBuild.BuildLinux` runs headless and logs `HTN native proof OK: backend=Mono plan=go_to_key,pickup_key,go_to_door,open_door,go_to_goal matchesFixture=True freeLogicCalls=1 unmanagedCallersOnly=True` (Steam Runtime check below) |
| Android arm64-v8a, IL2CPP | `libhtncore.so` (about 745 KB with ABI 7; 726 KB with ABI 6, 667 KB with ABI 5, 636 KB with ABI 4, 457 KB with ABI 3, 410 KB with ABI 2, 255 KB before), the NDK r27c (27.2.12479018) bundled in `AndroidPlayer/NDK`, clang 18, API 23, static libc++, 16 KB pages | ABI 7 plugin rebuilt in #66: it exports the 178 `htn_*` functions, its `LOAD` segments are 16 KB-aligned and it needs only `libc.so`, `libm.so` and `libdl.so`; the ABI 6 plugin of #65 exported the 153 `htn_*` functions, its `LOAD` segments are 16 KB-aligned and it needs only `libc.so`, `libm.so` and `libdl.so`; the ABI 5 plugin of #64 exported the 142 `htn_*` functions, its `LOAD` segments are 16 KB-aligned and it needs only `libc.so`, `libm.so` and `libdl.so` (`llvm-readelf`), as for the ABI 4 plugin of #62; no APK was built then (nor for ABI 4, 3 and 2 in #62, #61 and #60). ABI 1 (#146): build verified (IL2CPP, Gradle): a development APK holds `lib/arm64-v8a/libhtncore.so` and `libil2cpp.so`, every `.so` in it has 16 KB-aligned `LOAD` segments, `libil2cpp.so` imports the 24 `htn_*` functions from `htncore`, and its symbols contain the reverse P/Invoke wrappers of both callback forms; runtime on a device not run: the maintainer accepted the build as the proof, no device available (decision below) |
| Windows, macOS, iOS, consoles | `.dll`, universal `.dylib`, static `.a` | not available on this host |

**Binary size.** #60 roughly doubled the Linux and Android plugins (180 KB to 375 KB, 255 KB to
410 KB) and the WebGL archive (58 KB to 105 KB): the exact Float text uses `std::to_chars`, which
links the standard library's floating-point formatting with its tables (statically: libstdc++ on
Linux, libc++ on Android); a test library calling only the shortest form of `std::to_chars` with
the same static libstdc++ is already about 260 KB. Writing the digits with a small exact big-integer
routine instead would remove that, at the cost of owning more code. #61 (conditions, constraints,
effects, effect sets, and 68 ABI functions instead of 44) added about 110 KB to the Linux plugin,
47 KB to the Android plugin and 80 KB to the (unstripped, unlinked) WebGL archive. #62 (stable IDs
with their Unicode tables, the task model, the builder and its assembler, the validator, and 126 ABI
functions instead of 68) added about 250 KB to the Linux plugin, 180 KB to the Android plugin and
290 KB to the WebGL archive: mostly the instantiations of the standard containers and strings the
builder and validator use (maps keyed by text, vectors of declarations, sorting); the Unicode tables
are about 3 KB. #64 (the strategies, the generator and 142 ABI functions instead of 126) added about
64 KB to the Linux plugin, 32 KB to the Android plugin and 55 KB to the WebGL archive. #65 (the planner with
its strategy, records with candidates, statistics, trace, events and cost, the event forwarding and the
cost recorder of the ABI, and 153 ABI functions instead of 142) added about 68 KB to the Linux plugin,
59 KB to the Android plugin and 152 KB to the WebGL archive. #66 (the executable plan, the validation and 178
ABI functions instead of 153) added about 28 KB to the Linux plugin, 19 KB to the Android plugin and 30 KB
to the WebGL archive.

**Steam Runtime check** (rule 26; Steam Linux Runtime 3.0 "sniper", depot 3.0.20261110.268881,
pressure-vessel 0.20261110.0, from `SteamLinuxRuntime_sniper/VERSIONS.txt`; Steam need not run):

- `htn_tests` built by `build_linux_release.sh --tests <folder>` runs with
  `<steamapps>/common/SteamLinuxRuntime_sniper/run -- <folder>/htn_tests`: 904 tests, 0 failed in #66, 831 in #65, 728 in
  #64 (602 in #62, 38 in #152)
  (the container's `/etc/os-release` reads `Steam Runtime 3 (sniper)`).
- pressure-vessel uses the host's glibc when it is newer than the runtime's (here 2.44), so that run
  checks the runtime's library stack, not the floor. The floor is checked with the runtime's own
  glibc 2.31 (`sniper_platform_<version>/files/lib/x86_64-linux-gnu/`): with a folder holding
  `libc.so.6` and `libm.so.6` links to its `libc-2.31.so` and `libm-2.31.so`,
  `<that folder>/ld-2.31.so --library-path <links folder> <folder>/htn_tests` passes the 38 tests and
  `--list` resolves the new `libhtncore.so`, while the host-built `.so` of #146 fails there with
  ``version `GLIBC_2.38' not found`` (also 2.35, 2.34, 2.32).
- Linux proof player: `Unity -batchmode -nographics -quit -projectPath unity -executeMethod
  HtnGraph.NativeProof.Editor.NativeProofBuild.BuildLinux -nativeProofOutput <folder>/NativeProof.x86_64`
  builds a development Mono player (Standalone scripting backend set to Mono and restored, as is
  the build target) with the proof scene and define; run it with
  `<steamapps>/common/SteamLinuxRuntime_sniper/run -- <folder>/NativeProof.x86_64 -batchmode -nographics -logFile <file>`
  and look in `<file>` for `HTN native proof OK: backend=Mono ...`. The runner does not quit the
  player, so stop it after the line appears. Run in #152: the player log reports
  `Linux Kernel and distribution: Linux 7.3 Steam Runtime 3 64bit`, loads the plugin from
  `NativeProof_Data/Plugins/x86_64/libhtncore.so` (byte-identical to the committed one) and logs
  `HTN native proof OK: backend=Mono plan=go_to_key,pickup_key,go_to_door,open_door,go_to_goal matchesFixture=True freeLogicCalls=1 unmanagedCallersOnly=True`.
- The player itself cannot run on the runtime's own glibc 2.31: Unity 6000.6.2f1's
  `UnityPlayer.so` and the player executable import `GLIBC_2.34` symbols (`pthread_create`,
  `sem_init`, `pthread_getspecific`, ...; `check_glibc.py --max 2.31` lists them) and need
  `libgcc_s.so.1` and `libanl.so.1`. A Unity 6000.6 Linux game therefore needs glibc 2.34 on the
  host (inside sniper, pressure-vessel supplies the host's glibc when it is newer); the plugin's
  2.28 floor is below that and never the limiting factor. The plugin alone resolves on glibc 2.31
  (`ld-2.31.so --list`, as above).

**Build steps.**

- Linux `.so` (rule 26): `native/tools/build_linux_release.sh [--output <file.so>] [--tests <folder>]`
  runs, in `quay.io/pypa/manylinux_2_28_x86_64` pinned by digest (podman when on `PATH`, else
  docker), `cmake -S native -B /tmp/build -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=gcc
  -DCMAKE_CXX_COMPILER=g++ -DHTN_WARNINGS_AS_ERRORS=ON`, builds `htncore`, strips it
  (`strip --strip-unneeded`) to the Unity plugin path (default) and runs `check_glibc.py --max 2.28`
  on it. The repository is mounted read-only and only the output folder is writable; the container
  runs as the invoking user (`--userns=keep-id` with podman, `--user <uid>:<gid>` with docker),
  without network and with `--pull=never`, so the image must have been pulled once. gcc and g++
  are named explicitly because the static libstdc++ options of rule 2 apply to gcc only.
  `--tests <folder>` also builds `htn_tests` (libstdc++ and libgcc linked statically, so it runs
  anywhere the plugin loads), checks it, runs it in the container and copies it to `<folder>`.
  `build_unity_plugins.sh` calls this script for the Linux binary. The image's default toolchain is
  gcc-toolset-14 (gcc 14.2.1) with CMake 4.5.1; its `cc`/`c++` are gcc as well. The build is
  reproducible: two runs give byte-identical files. CI (`native-tests.yml`, job `linux-release`)
  runs the same build with `htn_tests` in the same container, runs the tests and the check on both
  files, and uploads the `.so` as the artifact `libhtncore-linux-x86_64`; job
  `committed-linux-binary` checks the committed `.so` on `ubuntu-latest`.
- WebGL `.a`: with `EM_CONFIG=<editor>/Data/PlaybackEngines/WebGLSupport/BuildTools/Emscripten/.emscripten`,
  `<that folder>/emscripten/emcmake cmake -S native -B native/build-webgl -DCMAKE_BUILD_TYPE=Release
  -DHTN_BUILD_SHARED=OFF -DHTN_BUILD_TESTS=OFF -DCMAKE_CXX_FLAGS=-fno-exceptions` then
  `cmake --build native/build-webgl --target htncore_static`. The archive must come from the Emscripten
  version of the editor that links it.
- WebGL proof player: `Unity -batchmode -nographics -projectPath unity -executeMethod
  HtnGraph.NativeProof.Editor.NativeProofBuild.BuildWebGL -nativeProofOutput <folder>` builds a
  development player with compression disabled, the scene `Assets/NativeProof/NativeProof.unity`
  and the define `HTN_NATIVE_PROOF`, which compiles `Assets/NativeProof/NativeProofRunner.cs` (it
  is excluded from every other build). Serve the folder (`python3 -m http.server`), open it, and
  look in the browser console for
  `HTN native proof OK: backend=IL2CPP plan=go_to_key,pickup_key,go_to_door,open_door,go_to_goal matchesFixture=True freeLogicCalls=1 unmanagedCallersOnly=True`.
- Android `.so`: with `<ndk>` = `<editor>/Data/PlaybackEngines/AndroidPlayer/NDK`,
  `cmake -S native -B native/build-android -DCMAKE_BUILD_TYPE=Release
  -DCMAKE_TOOLCHAIN_FILE=<ndk>/build/cmake/android.toolchain.cmake -DANDROID_ABI=arm64-v8a
  -DANDROID_PLATFORM=android-23 -DANDROID_STL=c++_static -DHTN_BUILD_TESTS=OFF` then
  `cmake --build native/build-android --target htncore` and
  `<ndk>/toolchains/llvm/prebuilt/linux-x86_64/bin/llvm-strip --strip-unneeded`. The CMake file
  adds `-Wl,--exclude-libs,ALL -Wl,--gc-sections -Wl,--no-undefined -Wl,-z,max-page-size=16384`
  for Android: NDK r27 still links with 4 KB pages by default, and Android 15+ devices with 16 KB
  pages (and Google Play) require 16 KB-aligned `LOAD` segments; check with
  `llvm-readelf -lW libhtncore.so` (alignment `0x4000`). `c++_static` links libc++ into the plugin
  with its symbols hidden, so the only dependencies are `libc.so`, `libm.so` and `libdl.so`, and
  the plugin neither ships nor depends on a `libc++_shared.so` whose version could differ from the
  one Unity puts in the APK. The resulting file exports only the `htn_*` functions (142 with ABI 5,
  68 with ABI 3).
  On the build host the NDK installed by Unity Hub had 35 absolute symbolic links (among them
  `clang`, `clang++`, `ld.lld`, `llvm-readelf`, `llvm-strip`) pointing into an `android-ndk-r27c`
  folder that does not exist after installation, so the NDK could not compile anything until they
  were rewritten as relative links to the same files.
- Android proof player: `Unity -batchmode -nographics -projectPath unity -executeMethod
  HtnGraph.NativeProof.Editor.NativeProofBuild.BuildAndroid -nativeProofOutput <file.apk>` builds a
  development APK with IL2CPP, ARM64 only, the application identifier
  `com.andersongacfilho.htngraph.nativeproof` (the project sets none for Android), the same scene
  and the same define, and restores every setting it changed. The callback evidence in the matrix
  came from one such build with the deprecated `EditorUserBuildSettings.androidCreateSymbols` set
  to `Debugging` (not kept in the script: its replacement, `UnityEditor.Android.UserBuildSettings`,
  only compiles where the Android module is installed). That build also writes a symbols zip and
  `<name>_BackUpThisFolder_ButDontShipItWithYourGame/il2cppOutput` beside the APK: the unstripped
  `libil2cpp.so` defines `ReversePInvokeWrapper_FreeLogicCallbacks_Check_…` and
  `NativeProofRunner_RejectAll_…` (compiled as a native entry point with `ScopedThreadAttacher`, no
  hidden `MethodInfo*`), both listed in `Il2CppReversePInvokeWrapperTable.cpp`, and every P/Invoke
  resolves `htn_*` in `"htncore"`. To check it on a device:
  `adb install -r <file.apk>`, start the app, then
  `adb logcat -s Unity | grep "HTN native proof"` must show the same `HTN native proof OK` line as
  WebGL.

**Android decision.** No Android device or emulator is available. The maintainer accepted a
successful IL2CPP ARM64 APK build as the Android proof of #146: the APK contains the plugin and
`libil2cpp.so`, the plugin is 16 KB-aligned, and the IL2CPP output contains the native entry points
of both callback forms. The proof runner has not run on a device; the `adb` commands above check it
when one is available.

### Unreal

Unreal links the C++ core directly (ADR 0002, #150): UBT compiles the core's sources in the module
`HtnGraphNative`, and the adapter module `HtnGraphCore` wraps them in engine types
([unreal](unreal.md), "Native core adapter"). `native/capi` is not compiled into Unreal.

- **Sync.** UBT compiles only files under a module folder and a plugin must be self-contained, so
  `unreal/Plugins/HtnGraph/Source/HtnGraphNative/` holds a byte-identical copy of the core:
  `core/include/` under `Public/`, `core/src/` under `Private/`, and `native/.clang-format` (so the
  `clang-format` hook checks the copy with the core's style). `python3 unreal/Tools/sync_native.py`
  writes it (adds, replaces and deletes files); `--check` writes nothing, lists each differing file
  as `<path>: differs`, `missing` or `not in native/core` and exits 1. Only `HtnGraphNative.Build.cs`
  is written by hand. No symbolic links (they break Windows checkouts). The check runs in the
  `unreal-native-sync` pre-commit hook (a staged file under `native/core/`, `native/.clang-format` or
  `HtnGraphNative/`), in `unreal-tests.yml` and in the `unreal-copy` job of `native-tests.yml`; the
  script's tests are `unreal/Tools/tests/` (hook `unreal-tool-tests`). A change to the core is made in
  `native/core` and re-synced, never in the copy.
- **Build settings of `HtnGraphNative`.** `PCHUsage = NoPCHs`, `bUseUnity = false` (the core's `.cpp`
  files have internal-linkage helpers with the same names), `bUseRTTI = false`,
  `bEnableExceptions = false` (the core never throws), `CppStandard = Cpp20`,
  `IWYUSupport = Full`, and `UnsafeTypeCastWarningLevel = Error` on top of UBT's default warnings
  (shadowing, `-Wundef` and unreachable code are errors with the `Latest` build settings; the
  implicit-conversion checks are off by default in UBT and turned on here). The core compiles
  without a warning under UBT with the engine's clang 20.1.8 and bundled libc++ on Linux, without a
  change to its sources for warnings. In modular builds the module is a shared library of its own:
  it defines `HTN_CORE_BUILD_SHARED` and gives its dependents `HTN_CORE_USE_SHARED` (`htn/api.hpp`;
  UBT compiles with `-fvisibility-ms-compat`, so unexported functions would not link). It has
  `bRequiresImplementModule = false` and no `IMPLEMENT_MODULE` (the core includes no engine header),
  so it is a link dependency of `HtnGraphCore` and is not listed in `HtnGraph.uplugin`; `Core` is
  its private dependency only so that UBT gives its binary the engine's `operator new`/`delete`
  (`PerModuleInline`), and memory the core allocates is freed by the same allocator in
  `HtnGraphCore`.
- **What compiles where.** `HtnGraphNative`: `native/core` only. `HtnGraphCore`: the adapter, with a
  private dependency on `HtnGraphNative`, so `htn/*.hpp` is visible to it and to no other module; a
  core header is included only through `Private/Native/HtnNativeCore.h`, which suspends the engine's
  `check` macro around the includes (the core declares virtual functions named `check`). The
  header-only events reach other modules only through the non-template wrappers of `HtnGraphCore`
  ([events](events.md), Unreal engine note). Fixture 01
  plans through the adapter in the conformance runner (`HtnGraph.Conformance.Fixtures.01-key-door-single-plan`).
