# Domain

## Scope

The task model: primitive tasks, compound tasks, methods and the immutable domain that holds them,
with stable IDs (#11); the fluent builder that produces the same model from code (#12); and the
validator that reports what a well-formed domain can still get wrong (#13).

## Concepts

- **Domain**: the whole graph: compound tasks, their methods, primitive tasks, and the named
  constraints and effect sets they use. Immutable once built and shared read-only by every agent.
- **Compound task**: an abstract task decomposed by one of its methods, listed in port order. A
  Behavior tag only orders tool lists; the planner ignores it.
- **Method**: one way to decompose a compound: preconditions (may it start?), invariants (does it
  still make sense to continue?) and an ordered list of subtasks, the numbered output ports.
- **Primitive task**: a leaf bound to an action ID, with preconditions and effect sets.
- **Stable ID**: the name-independent identifier every reference uses, so renaming breaks nothing
  and plans can be sent over a network later.

## Behavior

### The type and namespace named Domain

1. The type `Domain` lives in the namespace `HtnGraph.Domain`. Code inside any `HtnGraph.*`
   namespace places its `using` directives inside the namespace block, so the simple name
   `Domain` binds to the type (CONTRIBUTING.md).

### Task model

#### Stable IDs and names

2. A segment is `[a-z][a-z0-9_]*`. A task ID (compound or primitive) is one or more segments
   separated by `/` (`attack`, `combat/attack`). A method ID is a task ID, `.`, a segment
   (`attack.shoot`, `combat/attack.shoot`). A domain ID is one segment. Matching is ordinal ASCII.
3. The spec's `namespace.method` format is the unqualified case; qualification with `/` exists for
   included domains (#12) (D-C5-1).
4. IDs and names are trimmed. An ID that does not match its grammar, or a blank name, is rejected
   when the element is created. Names are free text ("Já tem A e B") (D-C5-2).
5. A segment can be derived from a display name: decompose (Unicode FormD), drop non-spacing marks,
   lowercase, replace each run of characters outside `[a-z0-9]` with one `_`, trim `_` at both
   ends; a result that is empty or starts with a digit is rejected. `"Get C"` gives `get_c`,
   `"Já tem A e B"` gives `ja_tem_a_e_b`, `"Atacar!"` gives `atacar`, `"Ensure  door-open"` gives
   `ensure_door_open`; `"2nd try"` and `"!!!"` are rejected.
6. Qualifying prefixes a task or method ID with a task ID and `/`.

#### Primitive task

7. A primitive has no action (null, reported by the validator, #13) or a non-blank, trimmed action
   ID, checked by the action layer (#21). Its preconditions hold when every constraint holds
   (conditions.md rule 10).
8. Planning applies every effect set in order; execution applies, in order, only the
   plan-and-execute sets (effects.md rule 11). Neither is atomic; errors propagate (spec
   `apply_effects`).

#### Method

9. A method is feasible when its preconditions and then its invariants all hold, stopping at the
   first failure. The spec merges the two dictionaries and keeps the invariant for a shared key;
   the plugin evaluates both (D-C5-4; the validator warns, #13). The invariant test alone checks
   only invariants and holds when there are none.
10. Each subtask is a primitive or a compound; any other task type is rejected when the method is
    created (D-C5-5). A method may have no subtasks (for example `already_has_key`), and the same
    task may appear several times.

#### Compound task and recursion

11. Methods are attached after the compound is created, so a method can call its own compound
    (recursion, the way to make loops) or a compound defined later:

```text
attack = compound "attack" (Behavior)
attack.fire   [Has Ammo]    -> aim, shoot, attack
attack.reload [Has No Ammo] -> reload
domain "combat" from [attack]
```

    A compound rejects a second method with the same ID (spec: `CompoundTask` refuses duplicate
    method IDs) and any new method once a domain has frozen it. Collecting the feasible methods
    clears the destination and appends every feasible method in port order (spec
    `get_feasible_methods`); it allocates nothing, and condition errors propagate.

#### Building a domain

12. Building a domain:
    1. Validates the ID (one segment) and the name.
    2. Discovers elements breadth-first: the compounds start with the declared ones in order (a
       compound declared twice is kept once); then, for each compound in that list, each method in
       port order and each subtask in port order, an unseen compound is appended to the compounds
       and an unseen primitive to the primitives. "Seen" means the same object. The methods are
       those of the compounds, in that order.
    3. Collects every problem instead of stopping at the first:
       - two different compounds with the same ID: `Duplicate compound ID '<id>'`;
       - two different primitives with the same ID: `Duplicate primitive ID '<id>'`;
       - a method ID appearing more than once in the domain, including one method attached to two
         compounds: `Duplicate method ID '<id>'` (D-C5-3). Compounds and primitives have separate
         ID spaces, so a compound `get_c` and a primitive `get_c` may coexist;
       - constraints: starting from the given library, then every constraint used by methods
         (preconditions, then invariants, in method order) and primitives (preconditions, in
         primitive order); a name already present with the same or an equal constraint is skipped;
         a different definition under the same name is `Two different constraints named '<name>'`;
       - effect sets: the same with the primitives' effect sets:
         `Two different effect sets named '<name>'`.
    4. Fails with all problems at once, if any.
    5. Freezes every compound. A compound frozen by another domain can belong to this one too.
13. A domain with no compounds is valid (an HDDL import may produce one; the validator reports what
    is missing).
14. Lookups by ID use ordinal maps built once; finding a method's compound uses a map built during
    discovery.
15. After building, nothing in the domain can change, so it is safe to share between agents and
    threads for reading. No static mutable state.

### Builder

The code path builds the same domain as the graph editor, so validation, logging and debugging
behave the same. A compound chooses among its methods, and each method has conditions and ordered
subtasks (instead of Fluid HTN's `Select`/`Sequence`). The spec has no builder.

#### Recording and building

16. Builder objects only record declarations; every model object is created when the domain is
    built, by an internal assembler. This leaves the builder free to use the design's names
    (`Compound`, `Method`, `Action`, `Condition`, `Effect`, `Task`).
17. `End()` only navigates: every declaration is registered when it is made, so a missing `End()`
    changes only the static type of the chain, and a sub-builder kept in a variable can still be
    used before building.
18. A builder builds once; building again, or using any builder after building, fails.
19. Building first collects every builder problem (rules 21–30) without stopping, and fails with
    all of them at once; with none, it creates the objects and builds the domain, whose own problems
    (rule 12) propagate unchanged.
20. Missing arguments and blank names fail at once; everything that depends on other declarations
    (derived IDs, references, duplicates) is checked when building.

#### IDs

21. The domain, compound and primitive IDs are the explicit ID or the ID derived from the name
    (rule 5). A method ID is the explicit full method ID or `<compound ID>.<derived segment>`. A
    name that yields no ID is reported as `Cannot derive an ID from <kind> name '<name>'; pass an
    explicit id`.
22. Two compounds with the same resulting ID: `Compound ID '<id>' is declared twice`; two methods:
    `Method ID '<id>' is declared twice`; two `Action` declarations with the same primitive ID:
    `Primitive '<id>' is declared twice; use UsePrimitive to reuse it`. A compound and a primitive
    may share an ID.

#### Subtasks and ports

23. A method's subtasks are its `Action`, `UsePrimitive`, `Call` and `Task` calls, in call order,
    which is the port order. Conditions and invariants may be interleaved without changing ports.
24. `Call(nameOrId)` resolves, when building, among the compounds declared in the builder and the
    included ones: first by exact name, then by exact ID. Several compounds with the name:
    `Call '<x>' in method '<id>' is ambiguous: <ids>`; none: `Method '<id>' calls unknown compound
    '<x>'`. Forward references and recursion are allowed.
25. `UsePrimitive(nameOrId)` resolves the same way among the primitives declared with `Action`
    anywhere in the builder and the included ones (`UsePrimitive '<x>' in method '<id>' is
    ambiguous: <ids>`, `Method '<id>' uses unknown primitive '<x>'`); the result is the declared
    instance, so the primitive is shared, not copied.
26. `Task(task)` adds the given object as is; an unsupported task type fails at once.

#### Constraints and effects

27. A constraint or effect set object is used as given. An inline definition
    (`Condition(name, define)`, `Invariant(name, define)`, `Effect(name, type, define)`) is created
    at once and registered in the builder's library.
28. A reference by name resolves, when building, against the builder's libraries: registered
    entries, inline definitions anywhere in the builder (whatever their order) and the qualified
    entries of included domains. An unknown name: `Method '<id>' references unknown constraint
    '<name>'` or `Primitive '<id>' references unknown effect set '<name>'`. Two different definitions
    under one name: `Two different constraints named '<name>'` (or effect sets); an equal
    definition registered twice is kept once.
29. The built domain's libraries are the builder's; the domain then adds anything used by object
    and not registered (rule 12).

#### Include

30. Including a domain copies it under the qualifier of its ID:
    - its compounds, methods and primitives are cloned with qualified IDs (rule 6); compound and
      primitive names become `<domain name>/<name>` (`Combat/Attack`); method names are kept;
    - its constraints and effect sets are cloned as `<domain name>/<name>` with the same
      conditions or effects, and registered in the builder's libraries;
    - the clone keeps the structure: subtasks, recursion, reuse, conditions, invariants, effects,
      Behavior tags and action IDs map to the clones of the same originals; world state keys and
      action IDs are never qualified;
    - including a domain that included others qualifies again (`movement/walk` in `combat` becomes
      `combat/movement/walk`);
    - included compounds follow the local ones, in include order;
    - including the same domain twice is a no-op; two different domains with the same ID:
      `Two included domains share the ID '<id>'`;
    - local methods call included compounds by qualified name (`Combat/Attack`) or ID
      (`combat/attack`).
31. The included domain is never modified; it stays valid and frozen.
32. A builder is not thread-safe; the built domain is immutable.

Examples:

```csharp
var domain = new DomainBuilder("MyDomain")
    .Compound("Get C")
        .Method("Já tem A e B")
            .Condition(hasAandB)
            .Condition(hasNotC)
            .Action("Get C").Do("demo.get_c").Effect(gainC).End()
        .End()
        .Method("Pegar A e B")
            .Condition(hasNotAnorB)
            .Action("Get A").Do("demo.get_a").Effect(gainA).End()
            .Action("Get B").Do("demo.get_b").Effect(gainB).End()
        .End()
    .End()
    .Build();
// Domain "mydomain"; compound "get_c" with methods "get_c.ja_tem_a_e_b" and
// "get_c.pegar_a_e_b"; primitives "get_c", "get_a", "get_b".

var combat = new DomainBuilder("Combat")
    .Compound("Attack").Behavior()
        .Method("Fire", "attack.fire")
            .Condition("Can Shoot", c => c.Greater("Ammo", 0))
            .Action("Aim").Do("demo.aim").End()
            .Action("Shoot").Do("demo.shoot").Effect("Shoot", EffectType.PlanAndExecute, e => e.Subtract("Ammo", 1)).End()
            .Call("Attack")
        .End()
        .Method("Reload")
            .Condition("No Ammo", c => c.LessOrEqual("Ammo", 0))
            .Action("Reload").Do("demo.reload").Effect("Refill", EffectType.PlanAndExecute, e => e.Set("Ammo", 6)).End()
            .UsePrimitive("Aim")
        .End()
    .End()
    .Build();
// attack.fire -> [aim, shoot, attack]; attack.reload -> [reload, aim] (same aim instance).
```

### Validation

A built domain is well formed by construction: invalid or duplicate IDs, unknown references,
conflicting names and unsupported task types cannot exist in it (rules 12 and 19). The validator
reports everything else, in one report that the editor's validation window (#45), the HDDL import
report (#38) and the logs share.

| Code | Severity | Element | Finding |
|---|---|---|---|
| `primitive-without-action` | Error | Primitive | no action bound |
| `unregistered-action` | Error | Primitive | action ID unknown to the action catalog |
| `method-id-prefix-mismatch` | Warning | Method | ID prefix differs from the compound's ID |
| `precondition-invariant-same-key` | Warning | Method | a key in both a precondition and an invariant |
| `method-without-subtasks` | Info | Method | no subtasks |
| `invariant-written-in-subtree` | Warning | Method | an invariant key written in the method's own subtree |
| `unguarded-recursion` | Warning | Compound | a recursion with no condition on its path |
| `opaque-logic` | Info | Constraint or EffectSet | a free-logic constraint or effect set (#59) |

#### Built-in rules, in order

33. `primitive-without-action`: every primitive, in order, with no action.
    `Primitive '<id>' has no action.`
34. `unregistered-action`: only when an action catalog is given; every primitive whose action the
    catalog does not know. `Primitive '<id>' uses action '<actionId>', which is not registered.`
35. `method-id-prefix-mismatch`: every method whose ID before the last `.` differs from its
    compound's ID (`attack.reload` under `combat` warns).
    `Method '<id>' belongs to compound '<compound>' but its ID prefix is '<prefix>'.`
36. `precondition-invariant-same-key`: one issue per key that appears in a precondition and in an
    invariant of one method, in order of first appearance in the preconditions. `Method '<id>'
    tests key '<key>' in a precondition and in an invariant; both are evaluated (the spec keeps
    only the invariant).`
37. `method-without-subtasks`: every method with no subtasks. `Method '<id>' has no subtasks
    (intentional for an already-satisfied case such as already_has_key).`
38. `invariant-written-in-subtree`: for each method with invariants, its subtree is every
    primitive reachable from its subtasks, where a compound contributes all its methods (any may be
    chosen), recursively, each compound visited once. Every effect of every set counts as a write,
    whatever its type or operator. One issue per written invariant key, in invariant order, naming
    the first writing primitive (subtasks in port order, depth first). `Invariant key '<key>' of
    method '<id>' is written by primitive '<primitive>' in the method's own subtree; the method
    would invalidate itself.` (`route.safe` with invariant `route_is_dangerous` and a subtask that
    sets `route_is_dangerous` warns; with no writer it does not.)
39. `unguarded-recursion`: compounds form a graph with an edge `C -> D` for each method of `C` and
    each position where it calls `D`, when the edge is unguarded: the method has no precondition or
    invariant condition (empty constraints do not count, a free-logic constraint counts) and no
    primitive before that position has a precondition condition or free-logic precondition. Each strongly connected component with more than one compound, or one
    compound with an unguarded edge to itself, is one issue on the component's smallest ID
    (ordinal), listing its IDs in ordinal order: `Recursion through <id1> -> <id2> -> ... has no
    condition on its path; planning can only stop at the depth limit.` (`attack.fire = [aim,
    shoot, attack]` with `Ammo > 0` does not warn; without conditions it warns; `loop_a` and
    `loop_b` calling each other give one warning on `loop_a`.) A recursion guarded only by
    `Constraint.Custom` is not reported.
39a. `opaque-logic` (#59), run after the seven rules above: every free-logic constraint of the
    library, in library order (kind `Constraint`, ID its name): `Constraint '<name>' is free logic
    (<origin>); its conditions are opaque to the graph, HDDL export and learning features.`; then
    every free-logic effect set (kind `EffectSet`): `Effect set '<name>' is free logic (<origin>); its
    effects are opaque to the graph, HDDL export, learning features and the invariant check.`
    `precondition-invariant-same-key` and `invariant-written-in-subtree` see no keys in free logic
    and report nothing for it; the Info entry states that blind spot.

#### Not checked here

40. Construction errors (rules 12 and 19) are not report entries; the asset loader (#42) and HDDL
    import (#38) convert such failures into report entries themselves.
41. The rule on plan-and-execute effects over keys mirrored from the Gameplay Ability System is
    Unreal-only (v2.0).

#### Report

42. Validation runs the built-in rules in order, then each additional rule in the order given.
43. A report orders issues by severity (error, warning, info), keeping the found order within a
    severity, so the same domain always gives the same text. Issues can be looked up by element
    kind and ID; merging two reports keeps this report's issues first within each severity.
44. A rule that fails makes validation fail (a broken rule is a bug, not a finding); rules never
    evaluate conditions, so domain content cannot make validation fail (D-C7-1).
45. The validator is stateless and reusable; the report is immutable. No static mutable state.
46. The action catalog is implemented by the action registry (#21).

## Errors

- Invalid IDs and blank names, a duplicate method ID in one compound, and the problems of rule 12:
  `Domain definition is invalid:` followed by one `- <problem>` line per problem, for example
  `- Invalid method ID 'Attack.Fire': expected compound.method in lowercase letters, digits and
  underscores`.
- An unsupported subtask type:
  `Task '<id>' has unsupported type <full type name>; use PrimitiveTask or CompoundTask`.
- Adding a method to a frozen compound: `Compound '<id>' belongs to a built domain and cannot change`.
- An unknown ID in a lookup: `Domain '<id>' has no <compound|primitive|method> '<id>'`.
- Builder problems (rules 21–30) are reported together in the same form as domain problems;
  building twice or using a builder after building:
  `The builder has already built its domain`; binding a second action:
  `Primitive '<name>' already has an action`.
- A name that yields no segment, an invalid qualifier, and asking for the compound of a method
  outside the domain are argument errors; missing collections, elements, states or destinations
  are programming errors.

## Divergences

- [D-C5-1](divergences.md): IDs may be qualified with `/`.
- [D-C5-2](divergences.md): tasks have a stable ID and a display name.
- [D-C5-3](divergences.md): method IDs are unique across the domain; task IDs per kind.
- [D-C5-4](divergences.md): a precondition and an invariant on the same key are both evaluated.
- [D-C5-5](divergences.md): an unsupported subtask type is rejected at creation.
- [D-C7-1](divergences.md): the plugin reports the validation of rules 33–39.

## Engine notes

### Unity

- Types live in `HtnGraph.Domain`: `ITask`, `PrimitiveTask`, `Method`, `CompoundTask`, `Domain` and
  `StableId`. The errors are `HtnGraph.DomainDefinitionException` (with `Problems`) and
  `HtnGraph.UnknownTaskTypeException` (with `TaskType`).
- A frozen compound throws `InvalidOperationException`; an unknown ID throws
  `KeyNotFoundException`; `StableId.FromName`, `StableId.Qualify` and `Domain.GetOwner` throw
  `ArgumentException`; null arguments throw `ArgumentNullException`.
- The task types are sealed in v0.1.
- The builder types are `DomainBuilder`, `CompoundBuilder`, `MethodBuilder` and
  `PrimitiveBuilder`; the internal `DomainAssembler` resolves references and clones includes.
  Builder problems throw `DomainDefinitionException`; misuse after building throws
  `InvalidOperationException`.
- Lambda actions (`.Do(ctx => ...)`) arrive with the action contract (#21).
- Validation types: `DomainValidator`, `ValidationReport`, `ValidationIssue`,
  `ValidationSeverity`, `ValidationElementKind`, `ValidationCodes`, `IActionIdCatalog` and
  `IDomainValidationRule`; the built-in rules are internal classes, one per file.

### Native

The native core (`native/core`, namespace `htn`, [native](native.md)) implements rules 2 to 46 with
the same IDs, order, problems, report and messages as the C# core (#62);
`HtnGraph.Tests.Native.DomainParityTests` runs every worked example of rules 11, 12, 21 to 30 and 33
to 39a, every builder problem and the argument errors, as one script against the C# core's
`DomainBuilder` and against the Unity adapter's `NativeDomainBuilder`, and compares the domains
(IDs, names, order, libraries), the exception types and messages and the validation reports. The
native tests port every test of #11, #12 and #13 and the domain tests of #59 with the C# names.

- **Model.** `htn::Domain` (`domain.hpp`) owns every element: `htn::CompoundTask`, `htn::Method`
  and `htn::PrimitiveTask` in the orders of rule 12 (compounds, primitives and methods each indexed
  from 0), subtasks as `htn::TaskRef` (kind and index, so reuse and recursion are indices into the
  same domain), preconditions and invariants as constraint ids and effects as effect set ids of its
  libraries, the action ID with a `has_action` flag (C# null). It is created whole and never
  changes, so planners and states on any thread share it. `htn::DomainDefinition` is the C# object
  graph with object identity as an index (a method attached to two compounds, two primitive objects
  with one ID), and `Domain::create` applies the C# constructors' checks and rule 12 to it;
  `get_compound`, `get_primitive` and `get_method` return `NotFound` with the C# lookup message, and
  `primitive_preconditions_satisfied`, `apply_planning_effects`, `apply_execution_effects`,
  `is_feasible`, `are_invariants_satisfied` and `collect_feasible_methods` are the C# task members.
- **Stable IDs.** `htn::StableId` (`stable_id.hpp`): the grammar of rule 2, `from_name` (rule 5) and
  `qualify` (rule 6) with the C# messages. `from_name` reads UTF-8 and reproduces .NET's
  `Normalize(FormD)`, the removal of non-spacing marks and `ToLowerInvariant` with two generated
  tables (`stable_id_tables.inc`, from `native/tools/generate_stable_id_tables.py`): the BMP ranges
  of category Mn and the BMP code points whose canonical decomposition is an ASCII letter or digit
  followed by marks only. A code point above U+FFFF reads as a separator, as its two surrogate code
  units do in C#, and invalid UTF-8 as a separator. The tables come from Unicode 16.0; the C# core
  uses its runtime's tables, so a mark added to Unicode after the runtime's version can read as a
  separator there and be dropped here (no worked example is affected).
- **Builder.** `htn::DomainRecorder` (`builder.hpp`) records declarations call by call, each call
  returning a `Status` (the C ABI's `htn_builder` is one), and `build()` is the C# `DomainAssembler`:
  rules 19 to 30 with the problems in the C# order, then `Domain::create`. Constraint and effect set
  objects (`new_constraint`, `new_opaque_constraint`, ...) are the C# `Constraint` and `EffectSet`
  instances; `register_*` is `AddConstraint`/`AddEffectSet` (an equal definition under a taken name
  kept once, a different one a build problem), and `add_*` adds a definition as a C#
  `ConstraintLibrary` would (a taken name is `Argument`, `Duplicate constraint name '<name>'`). The
  library id `register_*` and `add_*` return is final: the built library starts with the registered
  names in order of first registration (rule 29). `include` clones a built domain at once into the
  builder's keys and literals (so the included domain need not outlive the call); free logic is
  shared, not copied. `htn::DomainBuilder` is the fluent form for C++ code (Unreal, Godot) over the
  same recorder (`compound(...).method(...).condition(...).action(...).do_action(...)`, inline
  definitions as `condition(name, [&](ConditionListBuilder& c) { ... })`); since nothing throws, it
  keeps the first failure, ignores later calls and returns that failure from `build`.
- **Validation.** `htn::DomainValidator` (`validation.hpp`) runs rules 33 to 39a in order, then
  additional `htn::ValidationRule`s, into an `htn::ValidationReport` (rules 42 and 43,
  `issues_for`, `merge`, `to_string`); `htn::ValidationIssue::make` checks blank fields. The action
  catalog is an `htn::ActionIdCatalog`; `htn::ActionIdSet` holds the registered IDs the engine
  passes (through the C ABI, a list of IDs). Rule 39's components are found iteratively, so deep
  recursion chains do not grow the call stack.
- **Errors.** A build with problems is `Definition` with `problems()` in order and the formatted
  message (`Domain definition is invalid:` and one `- <problem>` line each); argument errors carry
  `ErrorInfo::argument` naming the C# parameter (`name`, `constraintName`, `effectSetName`,
  `nameOrId`, `compoundNameOrId`, `actionId`, `prefix`, `id`) with `Name must not be blank`; a second
  action is `InvalidOperation` (`Primitive '<name>' already has an action`); any call after
  `build()` is `Frozen` (`The builder has already built its domain`). Null arguments, `Task(ITask)`
  (prebuilt task objects), lambda actions (`Do(tick)`, with the action contract and native
  execution) and the frozen-compound check have no native counterpart.
- **Free logic and keys.** Free logic reads keys by id; an included domain's keys get the ids of
  the including domain, so logic meant to be included looks its keys up by name in the state it
  receives (`WorldState::symbols()`, `htn_state_find_key`, `NativeStateView.TryGet(string, ...)`).

### Unreal

The Unreal adapter (`HtnGraphCore`, #150, [unreal](unreal.md) rules 10 to 18) builds, validates and
plans domains in the native core.

- `FHtnNativeDomainBuilder` and its compound, method and primitive builders mirror `DomainBuilder`
  over the core's fluent `htn::DomainBuilder`; the first failure is kept and `Build` returns it as an
  `FHtnError` (`DomainDefinition` with every problem, `InvalidArgument`, `InvalidOperation`), with
  the core's messages. IDs are `FName`; names are `FString`.
- `Build` returns `TSharedRef<const FHtnNativeDomain>`: immutable, shared read-only by states,
  planners and agents on any thread, freed with its last reference; IDs, names and library contents
  are converted once, when it is created.
- `FHtnStableId::FromName` uses the native core's Unicode tables (not ICU, which #62 planned), so the
  IDs equal the Unity adapter's.
- `Validate` returns the core's report plus the Unreal-only Warning `key-case-collision` (element
  kind `Domain`, element ID the domain ID): `Keys '<a>' and '<b>' differ only by case and are the
  same key in Unreal.`, one per pair of spellings of one key in order of first appearance, only with
  case-preserving names (the editor).
