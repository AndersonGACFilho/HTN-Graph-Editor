# Specifications

## Purpose

These documents describe implemented behavior, engine-neutral, so that every engine port
(Unity C#, Unreal C++, Godot, Roblox Luau) implements the same rules. Each area file is created
or updated by the pull request that implements it: the issue is the plan, the spec file is the
record.

## Areas

| File | Area | Owner issues | Status |
|---|---|---|---|
| [`world.md`](world.md) | World values and world state | [#7](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/7), [#8](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/8) | complete |
| [`conditions.md`](conditions.md) | Conditions and constraints | [#9](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/9) | complete |
| [`effects.md`](effects.md) | Effects and effect sets | [#10](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/10) | complete |
| [`domain.md`](domain.md) | Task model, builder, validator | [#11](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/11), [#12](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/12), [#13](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/13), [#62](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/62) | complete |
| [`events.md`](events.md) | Typed events | [#14](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/14) | complete |
| [`planning.md`](planning.md) | Strategies, planner, planning events and cost | [#15](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/15), [#16](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/16), [#17](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/17), [#18](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/18), [#33](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/33), [#34](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/34) | partial |
| [`execution.md`](execution.md) | Executable plan, validation, actions, agent, shared facts, authority, replanning | [#19](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/19), [#20](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/20), [#21](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/21), [#22](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/22), [#23](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/23), [#24](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/24), [#35](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/35), [#36](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/36) | partial |
| [`replanning.md`](replanning.md) | Partial replanning from the lowest violated ancestor | [#35](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/35), [#36](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/36) | partial |
| [`networking.md`](networking.md) | Authority, no static state, reconstructible blackboard, worlds | [#24](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/24) | complete |
| [`diagnostics.md`](diagnostics.md) | Logging | [#25](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/25) | complete |
| [`unity.md`](unity.md) | Unity integration and Domain asset (engine-specific) | [#26](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/26), [#42](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/42) | partial |
| [`conformance.md`](conformance.md) | Fixture format and runner | [#6](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/6), [#27](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/27), [#39](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/39) | complete for v0.1 |
| [`cost.md`](cost.md) | Objectives, vector cost, scalarization | [#30](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/30), [#31](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/31) | partial |
| [`preferences.md`](preferences.md) | Preference sources | [#32](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/32) | complete |
| [`hddl.md`](hddl.md) | HDDL export and import | [#37](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/37), [#38](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/38) | complete |
| `editor.md` | Graph editor (engine-specific notes per engine) | [#41](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/41), [#43](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/43), [#44](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/44), [#45](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/45), [#46](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/46), [#47](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/47), [#54](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/54) | planned |
| `debugger.md` | Runtime debugger | [#48](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/48), [#49](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/49), [#50](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/50), [#51](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/51), [#52](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/52), [#53](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/53) | planned |
| [`unreal.md`](unreal.md) | Unreal host project, plugin modules, naming and test conventions, native core adapter (engine-specific) | [#56](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/56), [#150](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/150) | partial |
| [`demo.md`](demo.md) | Demo level, mechanics and patrol pipeline (engine-specific) | [#28](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/28), [#29](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/29) | partial |
| [`native.md`](native.md) | Native C++ core skeleton, C ABI, Unity and Unreal adapters and platform build matrix (ADR 0002) | [#146](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/146), [#152](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/152), [#62](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/62), [#150](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/150) | partial |
| [`divergences.md`](divergences.md) | Divergences from the executable spec | every issue with a divergence | complete |

Status is `planned` until the first owner issue merges, then `partial` or `complete` (or `complete for v0.1` when later owner issues extend the file).

## Structure of an area file

Every area file uses these headings, in order:

1. `# <Area>`
2. `## Scope`
3. `## Concepts`
4. `## Behavior`: numbered rules, in the same numbering style as the issues.
5. `## Errors`
6. `## Divergences`: links to rows of [`divergences.md`](divergences.md).
7. `## Engine notes`, with `### Unity` and `### Unreal` subsections, only when there is
   something engine-specific.

Engine-neutral text never names a Unity or Unreal API outside "Engine notes".

## Architecture contract

Every issue follows these rules. An issue that changes one of them updates this section.

### Repository layout

A monorepo: `native/` (the native C++ core of ADR 0002, see `native.md`), `unity/` (Unity
host project), `unreal/` (Unreal host project and plugin), `godot/` and `roblox/` (later
engines), `conformance/` (fixtures shared by every engine), `docs/` (`specs/` and `adr/`) and
`.github/`. The Unity plugin is the embedded package
`unity/Packages/com.andersongacfilho.htn-graph/`:

```text
Runtime/Core/        HtnGraph.Runtime
Runtime/Unity/       HtnGraph.Unity
Runtime/Native/      HtnGraph.Native (adapter over the native core's C ABI)
Plugins/             native core binaries (libhtncore per platform)
Editor/              HtnGraph.Editor
Tests/EditMode/      HtnGraph.Tests.EditMode
Tests/Conformance/   HtnGraph.Tests.Conformance
```

The Unreal plugin is `unreal/Plugins/HtnGraph/` (modules in [`unreal.md`](unreal.md)):

```text
Source/HtnGraphNative/   copy of native/core made by unreal/Tools/sync_native.py (never edited here)
Source/HtnGraphCore/     adapter over the native core (no UObject)
Source/HtnGraph/         UObjects, components, assets, Blueprint
Source/HtnGraphEditor/   editor
Source/HtnGraphTests/    automation specs and the conformance runner
```

### Assemblies

| Assembly | May reference |
|---|---|
| `HtnGraph.Runtime` | nothing; `noEngineReferences: true`, never `UnityEngine` or `UnityEditor` |
| `HtnGraph.Unity` | `HtnGraph.Runtime` and `UnityEngine`, never `UnityEditor` |
| `HtnGraph.Native` | `HtnGraph.Runtime` and `UnityEngine` (for `MonoPInvokeCallback`), never `UnityEditor` |
| `HtnGraph.Editor` | everything; editor only, excluded from player builds |
| `HtnGraph.Tests.EditMode` | the four assemblies above and the test runner |
| `HtnGraph.Tests.Conformance` | `HtnGraph.Runtime` and the test runner only |

### Namespaces

`HtnGraph`, `HtnGraph.World`, `HtnGraph.Conditions`, `HtnGraph.Effects`, `HtnGraph.Domain`,
`HtnGraph.Planning`, `HtnGraph.Execution`, `HtnGraph.Events`, `HtnGraph.Diagnostics`,
`HtnGraph.Unity`, `HtnGraph.Native`, `HtnGraph.Editor`. Namespaces follow folders below the
assembly folder.

### Core type names

| Area | Types |
|---|---|
| World (`HtnGraph.World`) | `WorldValue`, `WorldValueKind`, `OperatorSymbols`, `IReadOnlyWorldState`, `WorldState`, `TrialScope` |
| Conditions (`HtnGraph.Conditions`) | `ConditionOperator`, `Condition`, `Constraint`, `ConditionListBuilder`, `ConstraintLibrary`, `ConstraintEvaluation`, `UnsatisfiedCondition` |
| Effects (`HtnGraph.Effects`) | `EffectOperator`, `Effect`, `EffectType`, `EffectSet`, `EffectListBuilder`, `EffectLibrary` |
| Domain (`HtnGraph.Domain`) | `ITask`, `PrimitiveTask`, `CompoundTask`, `Method`, `Domain`, `StableId`, `DomainBuilder`, `CompoundBuilder`, `MethodBuilder`, `PrimitiveBuilder`, `DomainValidator`, `IDomainValidationRule`, `IActionIdCatalog`, `ValidationReport`, `ValidationIssue`, `ValidationSeverity`, `ValidationElementKind`, `ValidationCodes` |
| Planning (`HtnGraph.Planning`) | `IMethodSelectionStrategy`, `DepthFirstStrategy`, `RandomStrategy`, `DeclaredHeuristicStrategy`, `MethodScore`, `MethodScores`, `Planner`, `PlannerOptions`, `PlanningResult`, `MethodDecomposition`, `MethodOrderingException`, `PlanningStats`, `PlanningCost`, `PlanningCostRecorder`, `PlanningTraceEntry`, `PlanningTraceKind`, `InfeasibleMethod` |
| Execution (`HtnGraph.Execution`) | `ExecutablePlan`, `PlanValidator`, `PlanValidation`, `PlanViolation`, `PlanViolationKind`, `HtnAction`, `HtnActionAttribute`, `TaskStatus`, `ActionRegistry`, `ActionExecution`, `ActionInstancePool`, `AgentContext`, `HtnAgent`, `HtnAgentOptions`, `AgentTickResult`, `AgentStopReason`, `ReplanTrigger`, `PlanChange`, `SharedFact`, `SharedFactChannel`, `PlanningQueue`, `IAuthority`, `LocalAuthority` |
| Events (`HtnGraph.Events`) | `HtnEvent` |
| Diagnostics (`HtnGraph.Diagnostics`) | `IHtnLogger`, `NullHtnLogger`, `HtnLogLevel`, `HtnLogFormat`, `AgentLogging` |
| Unity (`HtnGraph.Unity`) | `DomainSource`, `HtnWorldBehaviour`, `HtnAgentBehaviour`, `HtnSensor`, `MethodSelectionOption`, `DepthFirstOption`, `RandomOption`, `DeclaredHeuristicOption`, `UnityHtnLogger` |

Exceptions live in the namespace `HtnGraph`: `WorldValueException`,
`MissingWorldKeyException`, `DomainDefinitionException` and `UnknownTaskTypeException`.
Division by zero throws `System.DivideByZeroException`.

### Conventions

Code conventions, test conventions and the process rules are in
[CONTRIBUTING.md](../../CONTRIBUTING.md).

### Executable spec

The Python planner of the research project htn-morl-agent is the executable specification
("the spec"); it is private. Its output wins; every deliberate difference is logged in
[`divergences.md`](divergences.md). Reference paths:

- `src/htn/utils.py`
- `src/htn/world/state.py`
- `src/htn/tasks/types/`
- `src/htn/planner/`
- `src/htn/strategy/`
- `src/htn/agent/`
- `src/htn/delegates/multicast_delegate.py`

### Tests across engines

Behavior is tested once, in `native/tests` (and, until the native core replaces it, in the C# core's
EditMode tests). Engine adapters test the adapter only: mapping, errors and messages, names, values,
wrappers and free logic. Every adapter or API test of an engine has a same-named test in the other
engines' adapters where the API exists; behavior tests are not mirrored.

## Conformance

The same scenarios run against the spec, the Unity plugin and the Unreal port, from the JSON
fixtures in [`conformance/`](../../conformance/). The fixture format and the runner are
described in `docs/specs/conformance.md` (#6).
