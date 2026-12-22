# Native core

## Scope

The native C++ core decided in [ADR 0002](../adr/0002-native-core-shared-by-engines.md): its
skeleton and Unity proof (#146), the glibc floor of its Linux binaries (#152), world values and the
world state with the full semantics of the C# core (#60, behavior in [world](world.md)), and
conditions, constraints, effects and effect sets with their free logic (#61, behavior in
[conditions](conditions.md) and [effects](effects.md)). It covers the `native/` layout and CMake
build, world values of the four kinds with every condition and effect operator, interned strings, a
world state with an undo log of nested trials, conditions and named constraints with their library,
evaluation and unsatisfied-condition report, effects and named effect sets with their library,
free-logic constraints and effect sets through C callbacks, a depth-first planner with method
backtracking over constraints and effect sets referenced by tasks and methods, the C ABI, the C#
adapter assembly `HtnGraph.Native`, and the per-platform build matrix with what was verified. The
rest of the core (#62 onward), replacing the C# core, and the Unreal and Godot adapters are out of
scope.

## Concepts

- **Core**: `native/core/`, namespace `htn`, standard C++20 and the standard library only, no
  engine types. It never throws: every failure is a `Status` plus an `ErrorInfo`.
- **C ABI**: `native/capi/`, the `extern "C"` functions of `htn/htn.h` (prefix `htn_`) over the
  core. Engines that cannot link C++ directly (Unity) use it.
- **Adapter**: engine code over the ABI that interns names, owns handles and turns error codes into
  the engine's errors. For Unity: the assembly `HtnGraph.Native`.
- **Handle**: an opaque pointer to a domain, state or planner, created and destroyed through the ABI.
- **Interned key**: a world state key name mapped once, in the domain, to a dense `int32` id; states
  and conditions use only the id.
- **Interned string**: a String value is an `int32` id. The domain interns its literals before it
  freezes (ids `0..N-1`); each state interns other texts (engine sensors) into its own overflow pool
  (ids `N` and up), looking in the domain first, so equal text has equal id within a state.
- **Core message**: the text of a failure, formatted by the core exactly as the C# core words it and
  carried by `ErrorInfo::message`; adapters show it unchanged.
- **Constraint and effect set libraries**: a domain's named constraints and effect sets, each with a
  dense `int32` id in order of addition and a unique (ordinal) name; methods and primitives reference
  them by id.
- **Free logic**: a constraint or an effect set written in the engine's language and called back by
  the core (`htn_check_fn` reads the state, `htn_apply_fn` writes it), with a name and an origin
  (the source file and line of a lambda, or the full type name of a class).
- **Call context**: a pointer given to one plan, evaluation or application call and passed to every
  free-logic callback of that call; adapters use it to route a caught exception back to the planner
  or state that made the call.

```text
native/
  CMakeLists.txt          targets htn_core, htncore_static, htncore; options below
  core/include/htn/       status.hpp operators.hpp value.hpp text.hpp string_pool.hpp world_state.hpp
                          free_logic.hpp conditions.hpp constraints.hpp effects.hpp domain.hpp
                          planner.hpp
  core/src/               one .cpp per header except status.hpp
  capi/include/htn/htn.h  the C ABI
  capi/src/htn_capi.cpp
  tests/                  self-contained runner (test_framework.hpp), one executable htn_tests;
                          one file per C# test class of #7, #8, #9, #10 and the condition and
                          effect classes of #59 (world_value_tests.cpp, constraint_tests.cpp, ...),
                          logic_support.hpp (free logic written in C++), allocation_counter.cpp
                          (counts operator new)
  tools/build_unity_plugins.sh   all Unity plugin binaries
  tools/build_linux_release.sh   the Linux binary, in the manylinux_2_28 container
  tools/check_glibc.py           glibc floor check of a Linux binary; tests in tools/tests/
```

## Behavior

### Build

1. CMake 3.20+, C++20, no compiler extensions, hidden symbol visibility, `-fno-fast-math`, and
   `-ffp-contract=off` (no fused multiply-add, so Float results match on every platform), and
   `-Wall -Wextra -Wpedantic -Wshadow -Wconversion -Wsign-conversion` (`/W4 /fp:precise` on MSVC).
   `HTN_WARNINGS_AS_ERRORS=ON` turns warnings into errors (CI and the plugin script set it).
2. Targets: `htn_core` (static, the core alone, for C++ adapters), `htncore_static` (static, C ABI
   and core in one archive, defines `HTN_STATIC`; for platforms that link plugins statically and
   for the tests) and `htncore` (shared, only the `htn_*` symbols exported; on Linux with gcc it
   links libstdc++ and libgcc statically and hides their symbols, so the `.so` is one
   self-contained file; on Android it hides the symbols of the static libc++ the same way and
   links with 16 KB pages, `-Wl,-z,max-page-size=16384`). Options: `HTN_BUILD_SHARED` (on),
   `HTN_BUILD_TESTS` (on).
3. The core has no mutable static or global state; tests may (the case registry).
4. `native/tests` builds one executable, `htn_tests` (registered with CTest), from a minimal runner
   with no third-party code. `htn_tests <filter>` runs the cases whose name contains the filter.
   Fixture 01 is transcribed by hand into `tests/capi_tests.cpp` (domain, plan and records); a JSON
   loader belongs to the native conformance runner that replaces the C# one, not to this skeleton.
   `tests/c_header_check.c` compiles `htn.h` as C99. Every test of the #7, #8, #9 and #10 test plans,
   and the tests of #59 about conditions, effects and their origin, has a case with the same name
   (`Throws<X>Exception` in a name reads as the status the core returns; a free-logic exception reads
   as a negative callback code); only the cases of C#-only API are left out (null strings, keys,
   conditions, effects, builders' `define` and constraint-entry conditions, implicit conversions, a
   wrong-kind accessor, the indexer, a null symbol, the compiler's caller capture, a class `Name`
   read once). `tests/allocation_counter.cpp` replaces the global `operator new` of the test binary
   with a counting one, so "does not allocate" cases compare the count before and after a warmed-up
   call.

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

10. Task IDs are `[a-z][a-z0-9_]*` segments separated by `/`; a method ID is `<compound ID>.<segment>`
    and its prefix must be the ID of the compound it is added to. IDs are unique across tasks and
    across methods (a primitive and a compound never share an ID, as in the fixture format).
11. A method's preconditions and a primitive's preconditions are constraints of the domain's library,
    referenced by id and evaluated in declaration order (data or free logic); the first one that does
    not hold makes the method infeasible or the primitive fail. A primitive's effects are effect sets
    referenced by id, applied in declaration order when it is planned (every type; execution is not
    native yet).
12. The domain is built by one owner and frozen by the first `htn_state_create` or
    `htn_planner_create`; every later construction call fails with `HTN_ERR_FROZEN`. A frozen domain
    is read-only and may be shared by planners on any thread.

### Planner

13. A plan call copies the given state once into the planner's simulated state and never writes the
    given state. Roots are planned in order at depth 0; when one fails, planning stops, the result
    keeps the planned prefix, and the planned-root count says how many roots planned
    ([planning](planning.md) rules 11 to 13).
14. For each compound, the feasible methods are collected first, then tried in port order
    (depth-first). Each attempt opens a trial; a failed subtask rolls the trial back and truncates
    the plan and the records to their lengths before the attempt; a successful method appends its
    record `{method, compound, start, end, depth}` after its subtasks' records (post-order).
    Fixture 01 gives `[go_to_key, pickup_key, go_to_door, open_door, go_to_goal]` with the records
    `ensure_has_key.acquire_key [0,2) 1`, `ensure_door_open.open_door [2,4) 1`,
    `escape.prepare_and_exit [0,5) 0` ([planning](planning.md) rules 18 to 21).
15. A compound at a depth equal to or above the depth limit fails without being expanded; the limit
    lies in `[1, 1024]`, default 64 ([planning](planning.md) rule 25).
16. An error from a condition, an effect, a constraint or effect set's free logic (a negative code,
    or the misuse of rule 9) aborts the call, naming the task or method and the constraint or effect
    set; the result is then empty and the given state untouched. Planning from inside the planner's
    own plan call (from a callback) fails with `HTN_ERR_REENTRANT`.
17. The planner owns its buffers (simulated state, overflow strings, undo log, trial frames, plan,
    records, feasible-method stack) and reuses them, so planning does not allocate after warm-up;
    the native tests check it by counting `operator new` (`Planner_TrialCycleOverThePlan_...`,
    `Plan_StateWithOverflowStrings_...`). A plan call refuses a state of another domain
    (`HTN_ERR_ARGUMENT`).

### C ABI

18. Every argument is blittable: integers, doubles, pointers and plain structs passed by pointer.
    `htn_value` is 16 bytes (`kind`, `reserved`, union of `int64 i` for Bool, Int and String (its
    id) and `double f`), `htn_record` 24 bytes, `htn_error` 64 bytes (`group`, `group_kind` and
    `argument` added in ABI 3), `htn_condition` 24 bytes, `htn_effect` 48 bytes,
    `htn_unsatisfied` 32 bytes, `htn_group_info` 24 bytes; the C++ side asserts these sizes. A String
    value is valid only with an id the receiving domain or state knows (`HTN_ERR_ARGUMENT`
    otherwise).
19. Buffers belong to the caller. `htn_planner_tasks` and `htn_planner_records` take a capacity,
    always write the full count, and return `HTN_ERR_CAPACITY` when the buffer is too small. IDs, key
    names and texts in are null-terminated UTF-8, copied by the core. Text out
    (`htn_state_string_utf8`, `htn_state_value_text_utf8`, `htn_state_text_utf8`, the three
    `*_last_error_message`, the `*_name_utf8`, `*_origin_utf8` and `*_text_utf8` of constraints,
    effect sets, conditions, effects and report entries) goes to a caller buffer of `capacity` bytes:
    `*out_length` is always the text's length in bytes without terminator; the text and a terminating
    0 are written when `capacity > length`, otherwise the call returns `HTN_ERR_CAPACITY` and writes
    nothing. `htn_domain_get_constraint` and `htn_domain_get_effect_set` return `HTN_ERR_NOT_FOUND`
    and copy the core message the same way into their own buffer, so a lookup on a frozen, shared
    domain writes nothing to it. `htn_constraints_find_unsatisfied` evaluates the constraints once
    and returns `HTN_ERR_CAPACITY` with the full count when the buffer is too small; a buffer of the
    total condition count (one entry per free-logic constraint) always suffices.
20. Every fallible function returns an `int32_t` status: `HTN_OK` (0), `HTN_NO_PLAN` (1) or a
    negative `HTN_ERR_*`. `htn_domain_last_error`, `htn_state_last_error` and
    `htn_planner_last_error` return the details of the last failure of that handle, and the matching
    `*_last_error_message` its core message (empty for failures the core leaves unworded: IDs, a
    frozen domain, callback codes, malformed arguments). Evaluating constraints and applying effect
    sets on a state report their failures in that state's last error. `htn_error.argument` names the
    C# parameter an `HTN_ERR_ARGUMENT` is about (`HTN_ARG_*`), and `htn_error.group` the constraint or
    effect set a failure came from (for a repeated name, `group_kind` names the library). No C++
    exception crosses the boundary: built with exceptions, every entry point catches; built without
    (WebGL), allocation failure aborts.
21. Domains are single-owner until frozen; states and planners are single-owner. A domain must
    outlive its states and planners. `htn_abi_version` returns `HTN_ABI_VERSION` (3; 2 was #60, 1
    the skeleton of #146). ABI 3 replaced `htn_primitive_add_condition`, `htn_primitive_add_effect`,
    `htn_method_add_condition` and `htn_method_add_callback` with constraints and effect sets
    referenced by id. The ABI has 68 functions:
    - domain: `htn_domain_create`, `_destroy`, `_intern_key`, `_intern_string` (String literals,
      before freezing), `_add_primitive`, `_add_compound`, `_add_method`, `_add_constraint` (a list of
      `htn_condition`), `_add_constraint_callback`, `_add_effect_set` (a list of `htn_effect`),
      `_add_effect_set_callback`, `htn_primitive_add_constraint`, `htn_primitive_add_effect_set`,
      `htn_method_add_constraint`, `htn_method_add_subtask`, `htn_domain_last_error`,
      `_last_error_message`;
    - libraries (read-only): `htn_domain_constraint_count`, `_find_constraint`, `_get_constraint`,
      `htn_constraint_info` (`htn_group_info`), `_name_utf8`, `_origin_utf8`, `_condition`,
      `_condition_text_utf8`, and the same eight for effect sets (`htn_domain_effect_set_count`, ...,
      `htn_effect_set_effect`, `_effect_text_utf8`);
    - state: `htn_state_create`, `_copy`, `_destroy`, `_set`, `_set_string` (interns the text),
      `_get`, `_count`, `_version`, `_intern_string`, `_string_utf8`, `_begin_trial` (returns an
      `int64` trial id, never 0), `_commit_trial`, `_close_trial`, `_trial_open`, `_trial_depth`,
      `_compare` and `_apply` (Compare and Apply of one value pair, the adapter's parity entry
      points; failures land in the state's last error), `_value_text_utf8`, `_text_utf8`,
      `_last_error`, `_last_error_message`;
    - evaluation on a state: `htn_constraints_satisfied`, `htn_constraints_find_unsatisfied`
      (`htn_unsatisfied` entries), `htn_constraints_find_unsatisfied_keys`,
      `htn_unsatisfied_text_utf8`, `htn_effect_set_apply`;
    - planner: `htn_planner_create`, `_destroy`, `htn_plan`, `htn_planner_tasks`, `_records`,
      `_planned_roots`, `_last_error`, `_last_error_message`; and `htn_abi_version`.

### Callbacks

22. A free-logic constraint is `htn_check_fn(const htn_state* state, void* user, void* context)`: it
    returns 1 when the constraint holds, 0 when not, and a negative value to abort the call with
    `HTN_ERR_CALLBACK` (the value in `htn_error.a`, the constraint in `htn_error.group`, the method or
    task in `htn_error.element` when planning). It reads `state` (the planner's simulated state or
    the evaluated state) through `htn_state_get`, a read-only view valid only during the call; a
    change of the state's version during the call is `HTN_ERR_INVALID_OPERATION` with the C# core's
    message. A free-logic effect set is `htn_apply_fn(htn_state* state, void* user, void* context)`:
    it writes through `htn_state_set` and `htn_state_set_string` only, a write handle valid only
    during the call, so an open trial undoes its writes; it returns 0, or a negative value
    (`HTN_ERR_CALLBACK`); a change of the trial depth is `HTN_ERR_INVALID_OPERATION`. Both receive the
    `user` pointer given at registration and the `context` given to the plan, evaluation or
    application call, and must not unwind: an engine exception never crosses them.
23. The C# adapter registers one static entry point per callback kind (`FreeLogicCallbacks.Check`
    and `.Apply`, `[MonoPInvokeCallback]`), with a `GCHandle` to the managed registration as `user`,
    freed with the domain. An entry point catches every exception, stores it in the sink of the
    planner or state that made the call (reached through `context`) and returns -1; after the native
    call returns, `NativePlanner.Plan` and the `NativeWorldState` evaluation methods rethrow that same
    exception object with its original stack. The effect entry point hands the managed logic a
    `NativeStateWriter` bound to a per-registration call scope, so a writer kept after its call
    throws `InvalidOperationException` instead of touching freed native memory.

### C# adapter

24. `HtnGraph.Native` references `HtnGraph.Runtime` (for `WorldValue`, the operators and the core's
    exception types) and `UnityEngine` (for `AOT.MonoPInvokeCallbackAttribute`). Public types:
    `HtnNative` (the P/Invoke bindings, PascalCase names with the C entry points), the blittable
    mirrors `HtnNativeValue`, `HtnNativeRecord`, `HtnNativeError`, `HtnNativeCondition`,
    `HtnNativeEffect`, `HtnNativeUnsatisfied`, `HtnNativeGroupInfo`, the enum `HtnNativeStatus`, and
    the wrappers `NativeDomain`, `NativeWorldState`, `NativePlanner`, `NativeStateView`,
    `NativeStateWriter`, `NativeTrialScope`, `NativeDecomposition`, `NativeConditionListBuilder`,
    `NativeEffectListBuilder`, `NativeConstraint`, `NativeEffectSet`, `NativeUnsatisfiedCondition`,
    and the free-logic bases `NativeConstraintBase` and `NativeEffectBase`. The domain, state and
    planner wrappers are `IDisposable`; a domain refuses to dispose while one of its states or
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
    and `Type` once); `AddMethodConstraint`, `AddPrimitiveConstraint` and `AddPrimitiveEffectSet`
    reference them by id; `TryGetConstraint`, `GetConstraint`, `ConstraintAt` (and the effect set
    equivalents) read the libraries back, conditions and effects as C# core objects and texts from
    the native core. `NativeWorldState.IsSatisfied`, `AreSatisfied`, `FindUnsatisfied`,
    `FindUnsatisfiedKeys` and `ApplyEffectSet` mirror `Constraint`, `ConstraintEvaluation` and
    `EffectSet.Apply`. `InternKey` returns the id of a known key also after the domain froze.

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
| `HTN_ERR_ARGUMENT` | -1 | null handle, id out of range, invalid operator, kind or String id, repeated entry key (`Duplicate world state key '<key>'`); for conditions, effects, constraints and effect sets the C# core's argument errors with `htn_error.argument`: `Invalid condition operator`, `Invalid effect operator`, `Invalid effect type`, `Source line must not be negative`, `Constraint name must not be empty`, `Effect set name must not be empty`, `Constraint class '<type>' has an empty Name`, `Effect set class '<type>' has an empty Name`, `Operator '=' does not use a Default (key '<key>').`, `Operator '<op>' on key '<key>' would divide by zero.`, `Duplicate constraint name '<name>'`, `Duplicate effect set name '<name>'` | `ArgumentException` with the core message and the C# parameter name (`name`, `value`, `defaultValue`, `logic`, `constraints`, `effectSets`), or `ArgumentOutOfRangeException` with the parameter and the value (`op`, `type`, `sourceLine`); also `ArgumentOutOfRangeException` for an unknown key in `NativeWorldState.Set` or `NativeStateWriter.Set`, an operator outside the enum in `Compare`/`Apply`, or a depth limit outside `[1, 1024]` |
| `HTN_ERR_CAPACITY` | -2 | caller buffer too small | handled inside the adapter (buffer grows) |
| `HTN_ERR_INVALID_ID` | -3 | ID breaks rule 10 | `DomainDefinitionException`: `Invalid task ID '<id>': expected lowercase letters, digits and underscores, segments separated by '/'` or `Invalid method ID '<id>': expected compound.method in lowercase letters, digits and underscores` |
| `HTN_ERR_DUPLICATE_ID` | -4 | ID already declared | `DomainDefinitionException`: `Duplicate <primitive\|compound\|method> ID '<id>'` |
| `HTN_ERR_TYPE` | -5 | operator on a kind it does not accept, or a power with no real result; a condition or effect created with a kind its operator rejects | `WorldValueException` with the core message: `Operator '<op>' requires numeric values. Got <Kind> and <Kind>.`, `Operator 'not' requires a Bool value. Got <Kind>.` or `Operator '**' has no real result for base <a> and exponent <b>.`, prefixed with `Condition '<condition>': ` or `Effect '<effect>': ` when a condition or effect evaluates it; at creation `Operator '<op>' requires a numeric expected value for key '<key>'. Got <Kind>.`, `Operator '<op>' requires a numeric value for key '<key>'. Got <Kind>.` or `Operator 'not' requires a Bool default for key '<key>'. Got <Kind>.` |
| `HTN_ERR_MISSING_KEY` | -6 | an effect other than Set on a missing key without a default | `MissingWorldKeyException(key, op)`, whose message equals the core's: `Cannot apply operator '<op>' to missing world state key '<key>' without a Default.` |
| `HTN_ERR_OVERFLOW` | -7 | Int result outside 64 bits, or a Float power overflows | `OverflowException` with the core message: `Operator '<op>' overflows a 64-bit integer: <a> <op> <b>.` or `Operator '**' overflows a double: <a> ** <b>.` |
| `HTN_ERR_CALLBACK` | -8 | free logic returned a negative value | the exception the managed logic threw, unchanged; otherwise (a raw callback) `InvalidOperationException`: `Free-logic constraint '<name>' failed with code <n>.` or `Free-logic effect set '<name>' failed with code <n>.` |
| `HTN_ERR_OUT_OF_MEMORY` | -9 | allocation failed | `OutOfMemoryException` |
| `HTN_ERR_FROZEN` | -10 | construction after freezing | `InvalidOperationException`: `The builder has already built its domain` |
| `HTN_ERR_UNSUPPORTED` | -11 | reserved for features not in the core; no current call returns it (the skeleton used it for effect operators beyond Subtract) | `NotSupportedException` |
| `HTN_ERR_REENTRANT` | -12 | plan call from inside the same planner's plan call | `InvalidOperationException`: `Planner.Plan is not reentrant.` |
| `HTN_ERR_DIVIDE_BY_ZERO` | -13 | divide, modulo or floor-divide by zero, zero to a negative power | `DivideByZeroException` with the core message: `Cannot divide by zero`, `Cannot modulo by zero`, `Cannot floor-divide by zero` or `Cannot raise zero to a negative power` |
| `HTN_ERR_INVALID_OPERATION` | -14 | committing a closed trial, closing a trial while a later one is open; free logic that changed the state it must only read, or the trial depth | `InvalidOperationException` with the core message: `The trial is not open`, `Trials must be disposed in reverse order of creation`, `Free-logic constraint '<name>' (<origin>) changed the world state; constraints must only read it.` or `Free-logic effect set '<name>' (<origin>) changed the trial depth from <before> to <after>; effects must not open or close trials.` |
| `HTN_ERR_NOT_FOUND` | -15 | no constraint or effect set has the name | `KeyNotFoundException` with the core message: `No constraint named '<name>'` or `No effect set named '<name>'` |

Messages in the table are the C# core's own: the core formats those of world values, the world state,
missing keys, conditions, effects, constraints, effect sets, libraries and free logic (numbers as the
C# core prints them, [world](world.md) Native engine note), the adapter builds the others;
`Tests/EditMode/Native/` compares them with the C# core's (`WorldValueParityTests` for every worked
example of [world](world.md) rules 8 and 12 to 17, `ConditionEffectParityTests` for the worked
examples of [conditions](conditions.md) and [effects](effects.md)).

Build tools (exit code 1 each):

- `build_linux_release.sh` without podman or docker: `build_linux_release.sh: podman or docker not found`.
- `check_glibc.py`, one line per problem: `<binary>: GLIBC_<x.y> required by <symbol> exceeds <max>`
  and `<binary>: unexpected dependency <soname>`; without `readelf`: `check_glibc.py: readelf not found`.

## Divergences

None from the spec, and none from the C# core for world values, the world state, conditions,
constraints, effects and effect sets (the inherited D-C1-1 to D-C1-5, D-C3-1, D-C3-2, D-C4-1 to
D-C4-4, D-C24-1 and D-C24-2 apply). The core still lacks features the C# core has (the domain
builder with its merge of equal definitions and `Include`, invariants, execution, candidates and
failed lists in records, strategies, events); they arrive with the native-core issues from #62
onward. The Float text of rare doubles can differ from the C# core's on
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
| Linux x86_64 editor, Mono | `libhtncore.so` (Linux x86_64: glibc ≥ 2.28, built in manylinux_2_28; gcc-toolset-14, Release, static libstdc++ and libgcc, stripped, about 483 KB with ABI 3 (375 KB with ABI 2, about 180 KB before #60, see Binary size); highest symbol version `GLIBC_2.17`; needs only `libc.so.6`, `libm.so.6` and the loader) | verified with the ABI 3 binary of #61: 246 EditMode tests (`HtnGraph.Tests.Native`, 86 of them `WorldValueParityTests`, 101 `ConditionEffectParityTests`) plan fixture 01 over constraints and effect sets, run free-logic constraints and effect sets, compare values, strings, trials, constraint and effect results, reports and messages with the C# core; the full EditMode suite passes (1661 tests). The ABI 2 binary was verified the same way in #60 (132 native tests, 1547 in all), the ABI 1 binary in #146 and #152 |
| WebGL, IL2CPP | `libhtncore.a` (about 186 KB with ABI 3; 105 KB with ABI 2, 58 KB before), the Emscripten 4.0.20 bundled in `WebGLSupport/BuildTools/Emscripten`, `-fno-exceptions` | ABI 3 archive rebuilt with the same toolchain in #61 (warnings as errors; it defines the 68 `htn_*` functions), as the ABI 2 archive was in #60; the player was not rebuilt then. ABI 1 (#146): build verified: IL2CPP and Emscripten link the archive (development player, 24 `htn_*` functions and both callback entry points in the `.wasm`); run verified in a browser (Chromium-based built-in browser): the proof logs `HTN native proof OK` with `matchesFixture=True freeLogicCalls=1 unmanagedCallersOnly=True` |
| Linux player, IL2CPP | same `.so` | not verified: the installed Linux module has only Mono variations |
| Linux player, Mono | same `.so` | ABI 1 binary (#152) verified inside Steam Linux Runtime sniper: the development player built by `NativeProofBuild.BuildLinux` runs headless and logs `HTN native proof OK: backend=Mono plan=go_to_key,pickup_key,go_to_door,open_door,go_to_goal matchesFixture=True freeLogicCalls=1 unmanagedCallersOnly=True` (Steam Runtime check below) |
| Android arm64-v8a, IL2CPP | `libhtncore.so` (about 457 KB with ABI 3; 410 KB with ABI 2, 255 KB before), the NDK r27c (27.2.12479018) bundled in `AndroidPlayer/NDK`, clang 18, API 23, static libc++, 16 KB pages | ABI 3 plugin rebuilt in #61: it exports the 68 `htn_*` functions, its `LOAD` segments are 16 KB-aligned and it needs only `libc.so`, `libm.so` and `libdl.so` (`llvm-readelf`); no APK was built then (nor for ABI 2 in #60). ABI 1 (#146): build verified (IL2CPP, Gradle): a development APK holds `lib/arm64-v8a/libhtncore.so` and `libil2cpp.so`, every `.so` in it has 16 KB-aligned `LOAD` segments, `libil2cpp.so` imports the 24 `htn_*` functions from `htncore`, and its symbols contain the reverse P/Invoke wrappers of both callback forms; runtime on a device not run: the maintainer accepted the build as the proof, no device available (decision below) |
| Windows, macOS, iOS, consoles | `.dll`, universal `.dylib`, static `.a` | not available on this host |

**Binary size.** #60 roughly doubled the Linux and Android plugins (180 KB to 375 KB, 255 KB to
410 KB) and the WebGL archive (58 KB to 105 KB): the exact Float text uses `std::to_chars`, which
links the standard library's floating-point formatting with its tables (statically: libstdc++ on
Linux, libc++ on Android); a test library calling only the shortest form of `std::to_chars` with
the same static libstdc++ is already about 260 KB. Writing the digits with a small exact big-integer
routine instead would remove that, at the cost of owning more code. #61 (conditions, constraints,
effects, effect sets, and 68 ABI functions instead of 44) added about 110 KB to the Linux plugin,
47 KB to the Android plugin and 80 KB to the (unstripped, unlinked) WebGL archive.

**Steam Runtime check** (rule 26; Steam Linux Runtime 3.0 "sniper", depot 3.0.20261110.268881,
pressure-vessel 0.20261110.0, from `SteamLinuxRuntime_sniper/VERSIONS.txt`; Steam need not run):

- `htn_tests` built by `build_linux_release.sh --tests <folder>` runs with
  `<steamapps>/common/SteamLinuxRuntime_sniper/run -- <folder>/htn_tests`: 38 tests, 0 failed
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
  one Unity puts in the APK. The resulting file exports only the `htn_*` functions (68 with ABI 3).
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

Unreal will link `htn_core` directly through a C++ adapter module (ADR 0002), not the C ABI; that
adapter is #60 onward.
