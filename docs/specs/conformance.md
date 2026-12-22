# Conformance

## Scope

The scenario format shared by every engine, the replay rules a harness follows, and the Unity
runner that loads the fixtures and compares a harness's result with the expectation (#6); the
harness that runs a scenario against the plugin and the fixtures of the guideline's cases 1 to
12 (#27). Partial replanning cases come with #39. The Unreal loader, serializer and runner over
the same files are #58.

## Concepts

- **Scenario**: one file in `conformance/fixtures/`, holding a domain in data form, a scripted
  episode (initial state, sensor changes, action statuses, goal) and the result the executable
  spec produces for it.
- **Feature**: a capability a scenario needs from the harness (`requires`). A runner reports a
  scenario as ignored, never failed, while its harness lacks a required feature.
- **Expected source**: `spec` when the expected result was produced by running the spec,
  `handWritten` (with a `rationale`) when the spec cannot run the case, for example a depth
  limit the spec does not have.
- **Harness**: the code that turns a scenario into plugin objects, runs the episode and returns
  the result in the same shape as `expected`.

## Behavior

### File format

1. Fixtures live in `conformance/fixtures/<id>.json`, one scenario per file. The `id` field
   equals the file name without extension and matches
   `^([0-9]{2}|partial-[0-9]{2})-[a-z0-9]+(-[a-z0-9]+)*$`; the prefix `00-` is reserved for
   format examples and `partial-NN-` names the partial-replanning cases (#39). Every engine
   finds the folder one level above its engine project folder (`unity/`, `unreal/`):
   `<engine project folder>/../conformance/fixtures`.
2. `conformance/schema/scenario.schema.json` (JSON Schema draft 2020-12) documents the format
   for every engine and for editors. Fixtures start with
   `"$schema": "../schema/scenario.schema.json"`.
3. Top-level fields (required unless marked optional):

| Field | Type | Meaning |
|---|---|---|
| `$schema` | string | optional; schema path |
| `id` | string | rule 1 |
| `title` | string | one line |
| `description` | string | optional; what the scenario proves |
| `requires` | string[] | feature names (see Features) |
| `expectedSource` | `"spec"` or `"handWritten"` | where `expected` came from |
| `rationale` | string | required when `expectedSource` is `"handWritten"` |
| `source` | `"spec"` or `"guideline"` | optional, default `"spec"`; `"guideline"` marks expectations derived by hand from the design guideline, which the generator never rewrites |
| `notes` | string | required when `source` is `"guideline"`: the rule-by-rule derivation of `expected` |
| `replanMode` | `"full"` or `"partial"` | optional, default `"full"` (the spec); the agent's `ReplanMode` |
| `domain` | object | rule 4 |
| `strategy` | object | optional, default `{"kind": "depthFirst"}`; rule 6 |
| `planner` | object | optional; `{"maxDepth": int}` |
| `state` | object | initial world state, `key: value` |
| `changes` | object | optional; `"<update>": {key: value}` (rule 8) |
| `scripts` | object | optional; `"<primitive id>": ["running", "success", ...]` |
| `goal` | conditions | rule 5 |
| `terminal` | conditions | optional |
| `maxTicks` | int | optional, default 100 |
| `stallLimit` | int | optional, default 5 |
| `rewards` | object | optional; `"<primitive id>": number`; required when `requires` has `returns` |
| `expected` | object | rule 9 |

4. `domain` has `primitives` (`"<id>": {"pre": conditions, "eff": effects}`, both optional),
   `compounds` (`"<id>": [method, ...]`, methods in port order) and `roots` (task IDs). A
   method is `{"id": "<compound>.<method>", "pre": conditions, "inv": conditions,
   "subtasks": [ids]}` with `pre` and `inv` optional and `subtasks` required (may be empty).
   Task IDs and method segments match `^[a-z][a-z0-9_]*$`; method IDs match
   `^[a-z][a-z0-9_]*\.[a-z][a-z0-9_]*$`. A primitive and a compound never share an ID.
5. Conditions use the spec's dictionary form `{"<key>": ["<op>", value]}` with `op` in `=`,
   `!=`, `>`, `<`, `>=`, `<=`. Effects use the same form with `op` in `=`, `+`, `-`, `*`, `/`,
   `%`, `**`, `//`, `not`; the operand of `not` is `null`. A fixture has at most one condition
   and one effect per key, as the spec does.
6. `strategy.kind` is `"depthFirst"` or `"declaredHeuristic"`. The latter has `scores`:
   `{"<method id>": {"constant": number} | {"stateKey": "<key>"}}`. Random strategies are not
   allowed: the spec and the plugin use different random generators.
7. Values: `true`/`false` are Bool; a number written without fraction or exponent is Int; any
   other number (including `1.0` and `1e3`) is Float; a string is String; `null` only as the
   operand of `not`. Loaders read the kind from the JSON token, never from the numeric value,
   so `1` and `1.0` stay distinct.
8. `changes` replays sensors as the spec's scripted sensor: update `0` is applied once before
   the first tick; update `n` is applied after tick `n` runs and before the goal and terminal
   conditions are checked. Facts are written in file order.
9. `expected` has the shape of the result in camelCase: `end`, `ticks`, `succeeded`, `plans`,
   `planStats`, `cost`, `ticksLog`, and `returns` only when the scenario has `rewards`. Inside:
   decompositions (`method`, `compound`, `start`, `end`, `depth`, `candidates`, `failed`), plan
   counters (`feasible`, `tried`, `backtracks`, `maxDepth`), cost (`plansBuilt`, `replans`,
   `feasible`, `tried`, `backtracks`, `maxDepth`, `decisions`), ticks (`tick`, `task`,
   `status`, `replanned`, `planned`, `remaining`, `violation`), violations (`kind`,
   `planIndex`, `replanTarget`, `method`, `failedConditions`) and returns (`reason`, then per
   method `method`, `value`, `steps`, `duration`, `complete`). Durations in milliseconds are
   never part of a fixture. Two optional lists check partial replanning (#39): `replans`, one
   entry per tick whose result carries a replan (`tick`, `trigger` among the `ReplanTrigger`
   names `NoPlan`, `PlanCompleted`, `ActionFailed`, `InfeasibleTask`, `UnjustifiedMethod`,
   `Requested`, `RootTasksChanged`, `scope` `Partial` or `Full`, `targetCompound` (null for
   `Full`), `levelsClimbed`, `excludedMethods`, `spliceStart`, `discarded`, `inserted`), and
   `aborts`, the `OnAbort` calls in order (`tick`, `task`). With `replanMode: "partial"`, `plans`
   lists per "plan decided" event the records it announces: after a partial replan only the
   inserted records, in absolute positions.
10. Expected values match the spec's observable output: decompositions in the order the spec's
    planner emits them (inner methods before the method that contains them), tick records only
    for ticks that ran (a tick that ends the episode with no plan has no record), returns
    rounded to 6 decimals.
11. `conformance/fixtures/00-format-example.json` is the smallest complete scenario and the
    reference for the format:

```json
{
  "$schema": "../schema/scenario.schema.json",
  "id": "00-format-example",
  "title": "One compound, one method, one primitive, goal set by a sensor",
  "requires": ["planning", "execution", "planningCost"],
  "expectedSource": "spec",
  "domain": {
    "primitives": { "do_work": { "eff": { "done": ["=", true] } } },
    "compounds": {
      "work": [ { "id": "work.do_it", "pre": { "done": ["=", false] }, "subtasks": ["do_work"] } ]
    },
    "roots": ["work"]
  },
  "state": { "done": false },
  "changes": { "1": { "done": true } },
  "goal": { "done": ["=", true] },
  "expected": {
    "end": "goal", "ticks": 1, "succeeded": true,
    "plans": [[ { "method": "work.do_it", "compound": "work", "start": 0, "end": 1,
                  "depth": 0, "candidates": ["work.do_it"], "failed": [] } ]],
    "planStats": [ { "feasible": ["work.do_it"], "tried": ["work.do_it"], "backtracks": 0, "maxDepth": 0 } ],
    "cost": { "plansBuilt": 1, "replans": 0, "feasible": 1, "tried": 1, "backtracks": 0, "maxDepth": 0, "decisions": 0 },
    "ticksLog": [ { "tick": 1, "task": "do_work", "status": "success", "replanned": true,
                    "planned": ["do_work"], "remaining": [], "violation": null } ]
  }
}
```

### Features

| Feature | Declare it when the scenario |
|---|---|
| `planning` | builds plans from roots (every scenario) |
| `execution` | runs the agent tick loop: actions, validation, replanning |
| `declaredHeuristic` | uses `strategy.kind = "declaredHeuristic"` |
| `planningCost` | checks `planStats` or `cost` |
| `depthLimit` | sets `planner.maxDepth` or relies on the depth limit |
| `returns` | has `rewards` and checks `returns` |

### Replay semantics

12. **Scripts.** Each time the agent ticks a primitive, the harness takes the next status of
    that primitive's script; once the script is exhausted, or when the primitive has none, the
    status is `success`.
13. **Changes.** Applied as rule 8.
14. **Goal and terminal.** After each tick and its changes, the goal and terminal conditions
    are checked: the goal ends the episode with `end: "goal"` and `succeeded: true`; a terminal
    condition ends it with `end: "failure"`. The order of the two checks follows the spec's
    episode loop (#27 records it).
15. **No plan.** A tick in which the agent has no plan and cannot build one ends the episode
    with `end: "no_plan"` and adds no tick record.
16. **Stall.** `stallLimit` consecutive failing ticks end the episode with `end: "stall"`.
17. **Budget.** Reaching `maxTicks` without another end gives `end: "budget"`; a truncated
    episode never counts as a success.

### Spec names and plugin IDs

18. Task names in the spec are task IDs in the plugin; method IDs (`compound.method`) are
    identical; violation kinds are written in the spec's upper snake case (`INFEASIBLE_TASK`,
    `UNJUSTIFIED_METHOD`), which a harness maps to the plugin's violation kinds.

### Adding a case

19. Pick the next free two-digit number and a kebab-case slug; write the input part (domain,
    state, changes, scripts, goal); declare the features it needs; produce `expected` by running
    the spec through the generator (rule 21), or write it by hand with `expectedSource:
    "handWritten"` and a `rationale` when the spec cannot run it; validate the file against the
    schema; run the conformance tests of every engine.

### Harness contract

20. A harness declares the features it supports and runs one scenario at a time, returning the
    result in the shape of `expected`. A runner finds the single harness of its engine; with
    none, every case is ignored; with a missing feature, the cases of that scenario are
    ignored; otherwise each aspect of the result (end, plans, plan counters, cost, tick log,
    returns) is compared as canonical JSON, one test per aspect. The `partial-*` fixtures also
    compare their `replans` and `aborts` together, one test case each (`P01_InnerInfeasible` …
    `P12_EmptyMethodBoundary`); the harness sets the agent's `ReplanMode` from `replanMode`.

### Plugin harness

22. The harness builds the plugin domain from the fixture: each primitive gets the action id
    `conformance.<id>`, one precondition constraint and one `PlanOnly` effect set (each omitted
    when empty); each compound gets its methods in file order, with one precondition and one
    invariant constraint (each omitted when empty); one object per task id is shared by every
    subtask and root naming it.
23. The strategy is depth-first or the declared heuristic with constant or state-key scores; the
    planner uses the fixture's `maxDepth` when present. Each primitive's script is one queue
    shared by every instance of its action, so a primitive planned twice consumes one script; an
    empty script returns `success`.
24. The blackboard starts from `state`, then update `0` of `changes`. The agent runs with the
    fixture's stall limit, no goal, no queue and local authority: the goal and terminal are the
    harness's, as the spec's world.
25. **Replay loop.** Before the loop the goal and terminal are evaluated. Each iteration counts a
    tick and ticks the agent. A tick that replans to an empty plan ends the episode with
    `no_plan` and no tick record. Otherwise the tick's changes are applied, the goal and terminal
    are evaluated, the tick record is appended, and a `Stalled` stop ends the episode.
26. **Goal before terminal.** The goal holding means done with success; otherwise the terminal
    holding means done without success. A missing key fails a condition. The end is `goal`,
    `failure`, `no_plan`, `stall` or, when the tick budget ran out, `budget`.
27. **Returns segmentation** (scenarios with rewards). A plan change closes the open segment,
    with reason `violation` when it carries a violation and `replan` otherwise, then opens one
    for the new plan when it has tasks. A successful task appends its reward (0 when absent); a
    failing task closes the segment with reason `failure`. After the loop an open segment closes
    with reason `end`. Each record reached by the rewards returns
    `Σ 0.99^(i-start) · reward[i]` over its executed part, its step count as duration, and whether
    its span ended within the rewards.
28. Plugin-only checks, outside the fixtures: case 3 aborts `take_detour` once on tick 2; case 5
    stops with `NoPlan` at depth limits 8 and 1024 without overflowing the stack; every case gives
    identical results when run twice, and the spec's tick log when validating on every tick.

### Cases 1 to 12

| Fixture | What it proves | Guideline case |
|---|---|---|
| `01-key-door-single-plan` | The key-door domain reaches the goal with one plan and no replan. | 1 |
| `02-opened-method-without-invariants` | An opened method without invariants is never unjustified, even when its own task falsifies its precondition. | 2 |
| `03-safe-route-invariant` | An invariant that turns false while the method runs makes it unjustified and replans. | 3 |
| `04-reused-primitive-target` | An infeasible primitive used in two methods targets the compound of the occurrence at the cursor. | 4 |
| `05-recursion-depth-limit` | A recursive compound without a stop condition fails at the depth limit (hand-written). | 5 |
| `06-durative-first-primitive` | A running first primitive opens its method, so falsifying the method's precondition is no violation. | 6 |
| `07-empty-method-at-cursor` | An empty method at the cursor is not opened and keeps its preconditions. | 7 |
| `08-single-feasible-not-decision` | A compound with one feasible method is not counted as a decision. | 8 |
| `09-declared-heuristic-ties` | The declared heuristic keeps port order on equal scores. | 9 |
| `10-unjustified-targets-own-compound` | An unjustified method redecomposes its own compound, not the inner one at the position. | 10 |
| `11-terminal-failure` | A terminal condition ends the episode without success. | 11 |
| `11-budget-truncation` | The tick budget truncates the episode without success. | 11 |
| `12-cut-spans-incomplete` | Spans cut by a failure or a violation report incomplete returns; a finished plan reports complete ones. | 12 |

### Partial-replanning cases (#39)

Partial replanning has no counterpart in the spec, so these expectations are derived by hand from
[replanning.md](replanning.md); every file is `source: "guideline"` with `notes` that walk through
the rules. All use `replanMode: "partial"` except P11. Unless stated, the domain is the delivery
example: `deliver.by_hand = [get_package, carry, drop]`, `get_package.from_shelf = [go_shelf,
pick]` and `get_package.from_truck = [go_truck, pick]`.

| Fixture | What it proves |
|---|---|
| `partial-01-inner-infeasible` | A blocked shelf redecomposes only `get_package` (target level 0, `from_shelf` excluded, splice at 0, `go_shelf` aborted). |
| `partial-02-open-method-invariant` | An opened method whose invariant fails is redecomposed from the cursor; the executed task stays. |
| `partial-03-climb-one-level` | With no other `get_package` method, the repair climbs to `deliver` and takes `by_drone`. |
| `partial-04-root-exhausted` | Both partial levels and the full replan fail; the agent stops with `NoPlan`; the full record keeps the exclusions. |
| `partial-05-action-failure` | A failed action keeps the plan one tick and is repaired at `get_package` from the cursor, with no abort. |
| `partial-06-boundary-state` | The redecomposition plans from the boundary state, where `unlock` has applied, so `pass.kick` is chosen. |
| `partial-07-revalidation-climb` | An inner repair that makes `carry` infeasible is discarded and the repair climbs to `deliver`. |
| `partial-08-exclusion-is-per-attempt` | A later repair may choose the method an earlier repair excluded. |
| `partial-09-running-action-kept` | A slice starting after the cursor leaves the running action alone. |
| `partial-10-records-shift` | Three tasks replace two: the ancestor grows and the later root shifts; `plans` shows only the inserted record. |
| `partial-11-full-mode-equivalence` | P1 with `replanMode: "full"` replans from the roots and announces every record, as the spec does. |
| `partial-12-empty-method-boundary` | An empty method record of an earlier sibling at the boundary is kept unchanged. |

### Generator (optional)

21. `conformance/generator/generate.py` (development only; needs a local checkout of the
    private spec on `PYTHONPATH`) reads the input part of each fixture, runs it through the spec
    with a scripted action, sensor and world following rules 7, 8 and 10, and rewrites
    `expected`. Fixtures with `expectedSource: "handWritten"` or `source: "guideline"` are never
    rewritten. The generator
    is documented here; writing it is not required yet.

## Errors

- A malformed fixture fails loading with a message `"<fileName>: <jsonPath>: <problem>"`, for
  example `"03-reused-primitive.json: $.domain.compounds.get_c[1].subtasks[0]: unknown task
  'get_x'"`. Loaders check, in order: well-formed JSON; required fields and JSON types; the ID
  (rule 1); known features; the expected source and rationale; operators valid for their
  position; `null` only as the operand of `not`; subtasks, roots, scripts and rewards naming
  defined tasks (scripts and rewards name primitives); task and method ID formats; unique method
  IDs; no ID shared by a primitive and a compound; scores naming defined methods with exactly
  one of `constant` and `stateKey`; non-negative integer change keys; `maxTicks` and
  `stallLimit` at least 1; a known `expected.end`; `expected.returns` present if and only if
  `rewards` is; a known `source`, with `notes` when it is `"guideline"`; known replan `trigger` and
  `scope` values.
- A missing fixtures folder: `"Conformance fixtures not found at '<path>'"`.
- More than one harness: `"Expected at most one IConformanceHarness, found: <type names>"`.

## Divergences

None in the format: it records the spec's observable behavior, and plugin-only behavior is a
`handWritten` expectation with a rationale. Case 5 is the only hand-written fixture (the spec has
no depth limit; see [D-C10-1](divergences.md)). Aborts of cases 1 to 12 are plugin-only and
checked outside the fixtures (rule 28); the `partial-*` cases record theirs in `expected.aborts`.
The partial-replanning divergence itself is [D-C30-1](divergences.md); its fixtures are
`source: "guideline"`.

## Engine notes

### Unity

- The runner lives in the assembly `HtnGraph.Tests.Conformance`
  (`Tests/Conformance/`, namespace `HtnGraph.Tests.Conformance`). It references only
  `HtnGraph.Runtime` among the plugin assemblies, may use `UnityEngine` and never `UnityEditor`.
- `ScenarioLoader.FixturesDirectory` is
  `Path.GetFullPath(Path.Combine(<project root>, "..", "conformance", "fixtures"))`, with the
  project root `Path.GetDirectoryName(Application.dataPath)`. `LoadAll` reads every `*.json`
  of the folder (not recursive), ordered by file name with `StringComparer.Ordinal`.
- JSON goes through Newtonsoft (`com.unity.nuget.newtonsoft-json` 3.2.2 in the host
  manifest, not in the plugin's `package.json`). The assembly references `Newtonsoft.Json.dll`
  and compiles only when the package is present: a `versionDefines` entry defines
  `HTN_CONFORMANCE_JSON`, which is in `defineConstraints`.
- `ConformanceTests` yields one case per scenario and aspect through `[TestCaseSource]`, named
  `<test name>(<scenario id>)`. With no harness, `Assert.Ignore("No conformance harness yet")`;
  with missing features, `Assert.Ignore` lists them. Each scenario runs once per test run;
  results are cached by scenario ID. An aspect no fixture has yet is reported as one ignored
  case named `<test name>(none)`.
- `HarnessLocator.Find` scans the assembly for non-abstract `IConformanceHarness`
  implementations with a public parameterless constructor: none gives `null`, one gives a new
  instance, more than one throws `InvalidOperationException`.
- `ScenarioResultSerializer.Serialize` writes camelCase properties in declaration order,
  `null` included, floats rounded with `Math.Round(value, 6, MidpointRounding.ToEven)` in the
  invariant culture, indented with two spaces and LF line ends, so equal results give
  identical text on any machine culture.
- The plugin harness is `PluginConformanceHarness` (with `HarnessObservations`), built on
  `ScenarioDomainFactory`, `ScriptedAction` and `SpanReturnCalculator`; plugin-only checks are in
  `ConformancePluginOnlyTests`. Every case of the fourteen fixtures runs; none is ignored.

### Unreal

The runner (#58) lives in the module `HtnGraphTests`, folder
`unreal/Plugins/HtnGraph/Source/HtnGraphTests/Private/Conformance/`. No type references
`HtnGraphCore`: the harness converts the scenario into core objects. The C# types map one to one
(`Scenario...` → `FHtnScenario...`, `IConformanceHarness` → `IHtnConformanceHarness`,
`ScenarioLoader` → `FHtnScenarioLoader`, `ScenarioResultSerializer` →
`FHtnScenarioResultSerializer`, `ScenarioFormatException` → `FHtnScenarioFormatError` returned in
`TValueOrError`); the result is a `FJsonObject` in the fixture shape, with no typed carriers.

1. **Fixtures path.** `FHtnScenarioLoader::GetFixturesDirectory()` is
   `FPaths::ConvertRelativePathToFull(FPaths::Combine(FPaths::ProjectDir(), TEXT("../conformance/fixtures")))`.
   `FPaths::ProjectDir()` is `<repository>/unreal/`, so one `..` reaches the repository root.
   `LoadAll()` reads every `*.json` of that folder (not recursive), ordered ordinally by file name;
   a test-only overload `LoadAll(Directory)` takes another folder. A missing folder returns an
   error with an empty `FileName` and the problem `Conformance fixtures not found at '<path>'`,
   the path resolved to absolute.
2. **Reading numbers.** The JSON is read with the engine pull reader `TJsonReader<TCHAR>`
   (`ReadNext`, `GetIdentifier`, `GetValueAsString`, `GetValueAsNumberString`,
   `GetValueAsBoolean`) into an ordered tree (object members in file order) on which the checks
   run in the C# order and with the C# messages and JSON paths. A number written without fraction
   or exponent is Int, parsed with `FCString::Strtoi64` and required to fit in `int64` (else
   `integer out of range` at its path); any other number is Float (`FCString::Atod`). A duplicate
   member name is a malformed-JSON error, as Newtonsoft's `DuplicatePropertyNameHandling.Error`.
   The typed deserialization of `expected` that the C# loader does (`MissingMemberHandling.Error`)
   is reproduced as a member table per result class: unknown members, containers where a
   primitive is expected and `null` in a non-nullable member fail with
   `invalid expected result: ...` at `$.expected`. Messages that C# copies from Newtonsoft (after
   `malformed JSON: ` and `invalid expected result: `) carry the Unreal reader's or the loader's
   own wording instead.
3. **Expected values.** `FHtnScenario::Expected` is a `FJsonObject` built from the same tree;
   numbers are `FJsonValueNumberString` and keep their literal text. It holds the members of the
   C# `ScenarioResult`: `returns`, `replans` and `aborts` are `null` when the fixture omits them,
   as the typed C# object has them. `ReplanMode`, `Source` and `Notes` are carried as in C#.
4. **Serializer.** `FHtnScenarioResultSerializer::Serialize` writes the canonical text by hand
   (not with `TJsonWriter`): keys ordered by one priority list that matches the declaration
   order of every C# result class (unknown keys after, ordinal), `null` written, two-space
   indent, LF, Newtonsoft's indented layout (`"key": value`, empty arrays `[]`), strings escaped
   as Newtonsoft does by default. Members typed `double` in C# (`value`, `duration`) are floats:
   rounded with half-to-even to 6 decimals (scale by 10^6, round, unscale, as
   `Math.Round(x, 6, MidpointRounding.ToEven)`) and printed in the shortest round-trip form
   with `.0` when integral (`1.0`); every other number is printed as an integer. The output for
   the expected part of every fixture is byte-identical to the Unity serializer's; the committed
   `Data/format-example-expected.unity.txt` is the Unity text for `00-format-example`.
5. **Runner spec.** `FHtnConformanceSpec` (`HtnGraph.Conformance.Fixtures`) loads every
   scenario in `Define()`; a load error defines one failing `It` `Fixtures_Load_Succeeds` with
   the error text. It calls `CreateConformanceHarness()` once and defines, per scenario and
   aspect present in `expected`, the `It` `<AspectTestName>(<scenario id>)` with the aspect test
   names of #27 (`ScenarioEnd_RunByHarness_MatchesExpected`,
   `ScenarioPlans_RunByHarness_MatchExpected`, `ScenarioPlanStats_RunByHarness_MatchExpected`,
   `ScenarioCost_RunByHarness_MatchesExpected`, `ScenarioTickLog_RunByHarness_MatchesExpected`,
   `ScenarioReturns_RunByHarness_MatchExpected`; Returns only when `expected.returns` is not
   null). With no harness, or a required feature missing from `GetFeatures()`, the case is
   defined with `xIt`; the single enabled `It` `Fixtures_Disabled_ReportsReasons` logs one
   `AddInfo` line per disabled scenario with the reason and the disabled case names, because the
   pinned engine's `xIt` registers nothing (see [unreal.md](unreal.md), Verified engine APIs).
   Each scenario runs once per session; results are cached by scenario id in the spec instance.
6. **Comparison.** Each enabled case selects the aspect from the harness result and from
   `Expected` (`End` is the object `{end, ticks, succeeded}`; a missing field is `null`),
   serializes both and calls `TestEqual(TEXT("<aspect> of <id>"), Actual, Expected)` once, so a
   failure logs both texts.
7. **Factory.** `HtnConformanceHarnessFactory.cpp` defines `CreateConformanceHarness()`
   returning `nullptr`; the conformance cases issue (#70) replaces its body. No registration and
   no static state.
