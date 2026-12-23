# Unreal

> **Engine: Unreal.** Engine-specific conventions of the Unreal port; behavior lives in the area files.

## Scope

The Unreal host project and the `HtnGraph` plugin (#56): the pinned engine version, the module map,
the naming rules every Unreal issue follows, the error model, the test conventions and the engine
APIs verified against the pinned version; and the adapter over the native core (#150, with the
error model, `FName` keys, domain ownership and the `key-case-collision` warning moved from #60 and
#62 by ADR 0002).

## Concepts

- **Host project**: `unreal/HtnGraphHost.uproject`, a C++ project whose game module only lets the
  plugin's C++ compile with it.
- **Plugin**: `unreal/Plugins/HtnGraph/HtnGraph.uplugin`, "HTN Graph Editor" 0.0.1, category AI.
- **Pinned version**: Unreal Engine **5.9** (`EngineAssociation` `5.9`, plugin `EngineVersion`
  `5.9.0`). Every later Unreal issue verifies uncertain engine APIs against it.

## Behavior

### Modules

| Module | Type | Depends on (public) | Depends on (private) | Rule |
|---|---|---|---|---|
| `HtnGraphNative` | Runtime | none | `Core` (only for the module binary's `operator new`/`delete`) | the sources of `native/core`, copied by `unreal/Tools/sync_native.py` and compiled by UBT; standard C++20, no engine header; not listed in `HtnGraph.uplugin` (a link dependency, no `IMPLEMENT_MODULE`) |
| `HtnGraphCore` | Runtime | `Core` | `HtnGraphNative` | the adapter over the native core: errors, names, values, wrappers, free logic; no `UObject`, no `CoreUObject`, no `Engine` |
| `HtnGraph` | Runtime | `Core`, `CoreUObject`, `Engine`, `HtnGraphCore` | none yet | UObjects, components, assets, Blueprint exposure, Visual Logger |
| `HtnGraphEditor` | Editor | `Core`, `CoreUObject`, `Engine`, `HtnGraphCore`, `HtnGraph` | `UnrealEd`, `Slate`, `SlateCore` | EdGraph editor and debugger; never loaded in a game build |
| `HtnGraphTests` | Editor | none | `Core`, `CoreUObject`, `Engine`, `HtnGraphCore`, `HtnGraph`, `HtnGraphEditor`, `Json` | automation specs only; exports nothing; `Json` for the conformance runner (#58) |

1. Each module has a `Build.cs` (`PCHUsageMode.UseExplicitOrSharedPCHs`) and a module `.cpp` with
   `IMPLEMENT_MODULE(FDefaultModuleImpl, <Module>)`; all load in the `Default` phase. The public API is
   exported with `HTNGRAPHCORE_API`, `HTNGRAPH_API` and `HTNGRAPHEDITOR_API`. The exception is
   `HtnGraphNative` (rule 10): `NoPCHs`, no unity build, no module `.cpp`, `bRequiresImplementModule`
   false, and the core's own export macro `HTN_CORE_API`.
2. Folders: `Public/` and `Private/` per module (`HtnGraphTests` only `Private/`); area subfolders
   mirror the Unity core (`World`, `Conditions`, `Effects`, `Domain`, `Planning`, `Execution`,
   `Events`, `Diagnostics`) and are created by the issue that adds their first file. Tests mirror
   production paths under `HtnGraphTests/Private/` with a top folder per module: `Core/`,
   `Runtime/`, `Editor/`, `Conformance/`.
3. No module enables exceptions or RTTI; errors are values (#60, `FHtnError` and `THtnResult<T>`),
   and programming errors use `checkf`.
4. `HtnGraphCore` includes only `Core` headers, its own and the native core's (`htn/*.hpp`, through
   `Private/Native/HtnNativeCore.h` only); no header outside `HtnGraphCore` includes a core header,
   and `HtnGraphCore`'s public headers only forward-declare core types. `HtnGraph` never depends on an
   editor module; `HtnGraphEditor` and `HtnGraphTests` are absent from game builds.

### Naming

5. A C# core type `X` becomes `FHtnX` (struct or class), `EHtnX` (enum class, `uint8` unless stated),
   `IHtnX` (pure C++ interface) or `THtnX` (template); UObjects are `UHtnX`, actors `AHtnX`. C#
   `string` IDs and world-state keys become `FName`; free-text names and messages `FString`;
   `IReadOnlyList<T>` becomes `TConstArrayView<T>` in parameters and `TArray<T>` in owned fields;
   dictionaries `TMap`; boolean fields `bX`. Members are PascalCase; public types use no namespace;
   internal helpers live in `namespace UE::HtnGraph::Private`.

### Tests

6. Specs are declared with `BEGIN_DEFINE_SPEC(F<Subject>Spec, "HtnGraph.<Area>.<Subject>", Flags)`,
   `<Area>` one of `Core`, `Runtime`, `Editor`, `Conformance` (the smoke spec is `HtnGraph.Smoke`).
   Each `It` is named `Subject_Condition_ExpectedResult` and holds one expectation; no `Describe`
   blocks unless an issue says so. Behavior is tested once, in `native/tests`; Unreal specs test the
   adapter (`HtnGraph.Core.Native*`: mapping, errors and messages, names, values, wrappers, free
   logic) and run the conformance fixtures through it. Every adapter or API test of an engine has a
   same-named test in the other engines' adapters where the API exists (the Unity adapter's
   `HtnGraph.Tests.Native` names, `Dispose` reading `Close` and `Throws<X>` reading `Returns<Kind>Error`);
   behavior tests are not mirrored. The engine joins the spec name and
   the `It` text with a dot, so a full path reads
   `HtnGraph.Core.WorldValue.Compare_IntAndFloatEqual_ReturnsTrue`.
7. Flags: `EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter`. In 5.9 the
   application flags are grouped by `EAutomationTestFlags_ApplicationContextMask`, and a test with
   no application flag fails a `static_assert`.
8. Commands (paths relative to the repository; `<UE>` is the engine root):
   build `<UE>/Engine/Build/BatchFiles/Linux/Build.sh HtnGraphHostEditor Linux Development
   -Project=<abs>/unreal/HtnGraphHost.uproject -WaitMutex -NoHotReload`; test
   `<UE>/Engine/Binaries/Linux/UnrealEditor-Cmd <abs>/unreal/HtnGraphHost.uproject
   -ExecCmds="Automation RunTests HtnGraph" -TestExit="Automation Test Queue Empty" -unattended
   -nopause -nullrhi -nosplash -nosound -abslog=<file>` (CI adds `-ReportExportPath=<dir> -log -stdout`
   and checks `index.json`; see CONTRIBUTING.md, "Unreal continuous integration"). `;Quit` inside `-ExecCmds` exits before the
   queue empties and skips specs; `-TestExit` waits for "Automation Test Queue Empty". Read results
   from the lines `Test Completed. Result={...}`: the process exits with 1 even when every spec passes,
   because the engine's own startup self-checks (5.9.0) log `LogAutomationTest: Error: Condition
   failed`. Rider opens `HtnGraphHost.uproject` directly (the engine is registered as `5.9` in
   `~/.config/Epic/UnrealEngine/Install.ini`).

9. Rider is the project's C++ editor: `Config/DefaultEditorSettings.ini` sets
   `PreferredAccessor=Rider Uproject` (on Linux the accessor names are `Rider Uproject` or
   `Rider <version> Uproject`, not the class name), so "Open in IDE" and double-clicking C++ in the
   editor open Rider. The engine's `RiderSourceCodeAccess` plugin finds Rider under `~`, `/opt`,
   `/usr/local/bin`, `/snap` or the Toolbox default; a Rider installed elsewhere needs a link whose name
   contains "Rider" in one of those places (for example `ln -s <rider install> ~/JetBrainsRider`).
   Verified in 5.9.0: the active accessor reports `Rider Uproject` with `CanAccessSourceCode` true.

### Native core adapter

10. **Modules.** `HtnGraphNative` compiles the copy of `native/core` made by `sync_native.py`
    ([native](native.md), Unreal engine note: sync, build settings, what compiles where);
    `HtnGraphCore` links the C++ core directly (`htn::DomainBuilder`, `htn::WorldState`,
    `htn::Planner`, ...), never the C ABI.
11. **Errors.** `FHtnError` (`Kind`, `Message`, `Key` for `MissingWorldKey`, `Problems` for
    `DomainDefinition`), `THtnResult<T>` = `TValueOrError<T, FHtnError>`, `FHtnVoidResult` =
    `TValueOrError<void, FHtnError>` (5.9 has the `void` specialization, built with `MakeValue()`)
    and `HTN_RETURN_IF_ERROR(Expression)` (evaluates once, returns `MakeError(StealError())`) live in
    `Public/HtnError.h`. `EHtnErrorKind` has one kind per C# exception type (`WorldValue`,
    `MissingWorldKey`, `DivideByZero`, `DomainDefinition`, `UnknownTaskType`, `MethodOrdering`,
    `Overflow`, `InvalidArgument`, `InvalidOperation`, `NotFound`, `Unsupported`, `OutOfMemory`) plus
    `Callback` (free logic reported a failure) and `InvalidId`/`DuplicateId` (statuses the C ABI no
    longer returns). `FHtnNativeErrors::KindOf` maps each core status to one kind (table in Errors);
    the message is the core's (`ErrorInfo::message`), and for the failures the core leaves unworded the
    adapter writes the same text as the Unity adapter's `NativeErrors` (`Planner.Plan is not
    reentrant.`, `Free-logic effect set '<name>' failed with code <n>.`, ...). Programming errors (a
    moved-from wrapper, a `NAME_None` key, a constraint or effect set id outside the library, a
    state of another domain, a depth limit outside `[1, 1024]`, a trial scope outliving its state)
    are `checkf`.
12. **Names.** World state keys are `FName`. `FHtnKeyTable` (one per domain) maps an `FName` to the
    core's interned key id and back; a lookup compares `FName`s (comparison index and number) and
    never converts a known name to text; a new key is converted to UTF-8 once, when it is interned.
    IDs, names and library contents are converted from UTF-8 once, when the domain is created, and
    kept as `FName` (IDs) and `FString` (names, texts). `FName` compares case-insensitively, so `HasA`
    and `hasa` are one key (D-U4-1), and `NAME_None` is not a key (D-U4-2).
13. **Values.** `FHtnWorldValue` (`Public/World/HtnWorldValue.h`) holds Bool, Int (`int64`), Float
    (`double`, kept as its bits) or String (`FString`) and converts to and from `htn::Value` without
    loss; a String's text is interned by the builder (literals) or by the state (run-time text) that
    stores it. `Compare`, `Apply`, `StrictEquals` and `ToString` run in the native core, so results,
    messages and Float texts are the C# core's. The operator, kind, effect type, task kind and
    validation enums equal the core's values (`static_assert` in `HtnNativeErrors.cpp`).
14. **Wrappers.** Move-only, single owner, RAII; a moved-from wrapper reports `IsValid()` false.
    `FHtnNativeDomainBuilder` mirrors the Unity adapter's `NativeDomainBuilder` over the core's
    fluent `htn::DomainBuilder` (`Key`, `AddConstraint`, `AddCustomConstraint`, `AddEffectSet`,
    `AddCustomEffectSet`, `Compound` → `FHtnNativeCompoundBuilder` (`Behavior`, `Method`, `End`) →
    `FHtnNativeMethodBuilder` (`Condition`, `Invariant`, `Action`, `UsePrimitive`, `Call`, `End`) →
    `FHtnNativePrimitiveBuilder` (`Do`, `Condition`, `Effect`, `End`), `Include`, `Build`); inline
    definitions go through `FHtnNativeConditionListBuilder` and `FHtnNativeEffectListBuilder`. As in
    the core, the first failure is kept, later calls are ignored and `Build` returns it; `Build`
    succeeds once, and a call after it makes `Build` return the frozen error. `Build` returns
    `TSharedRef<const FHtnNativeDomain>`: immutable, shared read-only by states, planners and agents
    on any thread, alive while a reference lives (states and planners hold one).
    `FHtnNativeDomain` exposes the keys, the constraint and effect set libraries
    (`FHtnNativeConstraint`, `FHtnNativeEffectSet` with their conditions, effects and C# texts), the
    compounds, methods and primitives, `Find*`/`Get*` by ID or name and `Validate`.
    `FHtnNativeWorldState` has `Num`, `GetVersion`, `GetTrialDepth`, `Contains`, `TryGet`, `Set`,
    `BeginTrial` (`FHtnNativeTrialScope`: `Commit`, `Close`, `IsOpen`; the destructor closes),
    `Copy`, `ToString` and the evaluation of constraints and effect sets (`IsSatisfied`,
    `AreSatisfied`, `FindUnsatisfied`, `FindUnsatisfiedKeys`, `ApplyEffectSet`).
    `FHtnNativePlanner` plans `FHtnNativeTaskRef` roots and exposes the tasks, the records
    (`FHtnNativeDecomposition`), the planned-root count and the depth limit.
15. **Free logic.** A constraint may be a `TFunction<bool(const FHtnNativeWorldStateView&)>` and an
    effect set a `TFunction<bool(FHtnNativeWorldStateWriter&)>` (`AddCustomConstraint`,
    `AddCustomEffectSet`, origin from `UE::FSourceLocation::Current()`); the core calls them directly
    (no callback crossing): the adapter's `htn::ConstraintLogic` and `htn::EffectLogic` subclasses hold
    the functions, and the plan or evaluation call passes the domain's key table as the core's call
    context, so views and writers resolve `FName` keys. No exceptions exist, so free logic reports
    only through its return value: a constraint answers whether it holds; an effect set returns false
    to abort the call with a `Callback` error. Free logic is equal only to itself (C++ functions have
    no delegate equality). Class forms and Blueprint free logic come with #71.
16. **Threading.** As the core: a domain is shared read-only; states, builders and planners have a
    single owner; no check on use from a second thread.
17. **Stable IDs.** `FHtnStableId` (`Public/Domain/HtnStableId.h`) runs the core's grammar,
    `FromName` and `Qualify`. `FromName` uses the core's own Unicode tables (Unicode 16.0, the same
    results as the Unity adapter), not ICU: #62 planned ICU's NFD with a Latin table fallback, and the
    native core made both unnecessary (one implementation, no dependency on the engine being built
    with ICU, the same IDs in every engine).
18. **Key case collision (Unreal-only validation rule).** `FHtnNativeDomain::Validate` adds, after the
    core's rules, one Warning `key-case-collision` (element kind `Domain`, element ID the domain ID,
    message `Keys '<a>' and '<b>' differ only by case and are the same key in Unreal.`, spellings in
    order of first appearance) for each pair of spellings of one key: a key used with two spellings
    through the builder, or two core keys from an included domain that are one `FName`. It needs
    case-preserving names (`WITH_CASE_PRESERVING_NAME`, the editor); without them it never reports.

19. **Events.** `THtnEvent<PayloadType>`, `FHtnEventSubscription` and `FHtnEventSubscriptionSet`
    (`Public/Events/`) wrap the core's `htn::Event`, `htn::EventSubscription` and
    `htn::EventSubscriptionSet` through a non-template erased event and `TPimplPtr`s, so no core
    header reaches the public headers ([events](events.md), Unreal engine note, rules 1 to 7). An
    unbound handler is `checkf` (`Subscribe requires a bound handler`).

20. **Strategies.** `IHtnMethodSelectionStrategy`, `FHtnDepthFirstStrategy`, `FHtnRandomStrategy`
    (the core's `System.Random` reproduction, not `FRandomStream`), `FHtnDeclaredHeuristicStrategy`
    with `FHtnMethodScore` and `FHtnMethodScores` (`Public/Planning/`) wrap the core's strategies over
    native method indices and a `FHtnNativeWorldStateView` ([planning](planning.md), Unreal engine
    note, rules 1 to 7). `EHtnNativeStatus::MethodOrdering` (-17) maps to
    `EHtnErrorKind::MethodOrdering`.

21. **Planner.** `FHtnPlanner`, `FHtnPlannerOptions`, `FHtnPlanningResult`, `FHtnMethodDecomposition`,
    `FHtnPlanningStats`, `FHtnPlanningTraceEntry` (with `EHtnPlanningTraceKind` and
    `FHtnInfeasibleMethod`), `FHtnPlanningCost` and `FHtnPlanningCostRecorder` (`Public/Planning/`, #65)
    wrap the core's planner, records, events and cost over native indices ([planning](planning.md),
    Unreal engine note, rules 8 to 16). The planner runs any `IHtnMethodSelectionStrategy` as the core's
    callback strategy (`GetDebugName()` names it in the method-ordering message) and subscribes the
    core's events only while its `THtnEvent`s have subscribers. `EHtnNativeStatus::UnknownTaskType`
    (-18) maps to `EHtnErrorKind::UnknownTaskType`. `FHtnNativePlanner` stays the index-level planner
    (depth-first) over the same core planner. The conformance runner's native path plans every
    fixture's first plan with `FHtnPlanner`.

22. **Execution.** `FHtnExecutablePlan`, `EHtnPlanViolationKind`, `FHtnPlanViolation`, `FHtnPlanValidation`
    and `FHtnPlanValidator` (`Public/Execution/`, #66) wrap the core's executable plan and plan validation
    over native indices ([execution](execution.md), Unreal engine note, rules 1 to 6): plans are immutable
    values whose copies share the core plan's arrays, a non-empty plan keeps its domain alive, the
    validator holds nothing, and a violation is shared as `TSharedPtr<const FHtnPlanViolation>` with an
    independent copy of the state reaching it. Misuse of a complete plan and a state of another domain are
    `checkf`; a record beyond the tasks is `InvalidArgument` with the core's message.

## Errors

| Native status | `EHtnErrorKind` | Message |
|---|---|---|
| `Argument`, `Capacity` | `InvalidArgument` | the core's (C# argument messages); unworded ones `Native HTN call failed with status <status>.`; an unknown key in `Set`: `Unknown key '<key>' for this domain.` |
| `InvalidId`, `DuplicateId` | `InvalidId`, `DuplicateId` | not returned by the core since ABI 4 |
| `Type` | `WorldValue` | the core's |
| `MissingKey` | `MissingWorldKey` (`Key` set) | the core's: `Cannot apply operator '<op>' to missing world state key '<key>' without a Default.` |
| `Overflow`, `DivideByZero` | `Overflow`, `DivideByZero` | the core's |
| `Callback` | `Callback` | `Free-logic effect set '<name>' failed with code -1.` |
| `OutOfMemory` | `OutOfMemory` | `The native HTN core is out of memory.` |
| `Frozen` | `InvalidOperation` | `The builder has already built its domain` |
| `Unsupported` | `Unsupported` | `The native HTN core does not support this operation yet.` |
| `Reentrant` | `InvalidOperation` | `Planner.Plan is not reentrant.` |
| `InvalidOperation` | `InvalidOperation` | the core's (`The trial is not open`, `Trials must be disposed in reverse order of creation`, `Primitive '<name>' already has an action`, free-logic misuse) |
| `NotFound` | `NotFound` | the core's: `No constraint named '<name>'`, `No effect set named '<name>'` |
| `Definition` | `DomainDefinition` (`Problems` set) | the core's: `Domain definition is invalid:` and one `- <problem>` line per problem |
| `MethodOrdering` | `MethodOrdering` | the core's: `Strategy <name> returned an invalid order for task '<id>': expected a permutation of [<ids>], got [<ids>].` |
| `UnknownTaskType` | `UnknownTaskType` | `Task '<none>' has unsupported type null; expected Primitive or Compound.` (a null root, #65) |

## Divergences

- [D-U4-1](divergences.md): world state keys are `FName` and compare case-insensitively.
- [D-U4-2](divergences.md): the empty key is not representable.

## Engine notes

### Unity

Not applicable: the Unity layout is described in [unity.md](unity.md).

### Unreal

#### Verified engine APIs

| API | Header | Verified in | Issue | Notes |
|---|---|---|---|---|
| `EAutomationTestFlags::EditorContext`, `ProductFilter`, `EAutomationTestFlags_ApplicationContextMask` | `Misc/AutomationTest.h` | 5.9.0 | [#56](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/56) | enum class flags; the mask is a namespace-level `constexpr` |
| `BEGIN_DEFINE_SPEC` / `It` path joining | `Misc/AutomationTest.h` | 5.9.0 | [#56](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/56) | spec name and `It` text joined with a dot: `HtnGraph.Smoke.CoreModule_AfterStartup_IsLoaded` |
| `-NoShaderCompile` | command line | 5.9.0 | [#57](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/57) | not used: with it the editor crashes at startup (`FShaderCompilerStats::GetTotalShadersCompiled`, null `TNotNull`) |
| `-ReportExportPath=<dir>` → `index.json` | command line | 5.9.0 | [#57](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/57) | UTF-8 with BOM; top-level `succeeded`, `succeededWithWarnings`, `failed`, `notRun`, `inProcess`, `totalDuration`, `tests[]` with `fullTestPath` and `state` (`Success`, `Fail`) |
| `IWYUSupport` (`IWYUSupport.Full`) | `ModuleRules` (UBT) | 5.9.0 | [#57](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/57) | property exists; `Full` is already the default, set explicitly in every plugin `Build.cs` |
| `-TestExit="Automation Test Queue Empty"` | command line | 5.9.0 | [#56](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/56) | `;Quit` in `-ExecCmds` ran only two of three specs |
| `TJsonReader<TCHAR>::GetValueAsNumberString()` | `Serialization/JsonReader.h` | 5.9.0 | [#58](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/58) | returns the literal text of the current number token, so the conformance loader uses the engine pull reader and has no own tokenizer (no `FHtnScenarioJsonTokenizer`); Int/Float is decided from the literal (fraction or exponent means Float) |
| `FJsonValueNumberString` (`TJsonValueNumberString<TCHAR>`) | `Dom/JsonValue.h` | 5.9.0 | [#58](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/58) | keeps a number as its literal text; `PreferStringRepresentation()` is true and `TryGetString` returns the literal; used for every number of `FHtnScenario::Expected` |
| `FJsonObject::Values` key type | `Dom/JsonObject.h` | 5.9.0 | [#58](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/58) | `TMap<UE::FSharedString, TSharedPtr<FJsonValue>>` (since 5.8), so `GetKeys(TArray<FString>&)` does not compile; iterate the map and convert with `FString(*Pair.Key)` |
| `TValueOrError<void, E>` | `Templates/ValueOrError.h` | 5.9.0 | [#150](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/150) | specialization exists: `MakeValue()` with no argument, `HasValue`/`HasError`/`GetError`/`StealError`; so `FHtnVoidResult` is `TValueOrError<void, FHtnError>` (#60 rule 2) |
| `bRequiresImplementModule`, `PerModuleInline.gen.cpp` | `ModuleRules` (UBT) | 5.9.0 | [#150](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/150) | a module without `IMPLEMENT_MODULE` builds and links as a dependency; UBT adds the engine's `operator new`/`delete` to a module binary only when `CORE_API` is defined there, hence `HtnGraphNative`'s private `Core` dependency |
| `-fvisibility-ms-compat` | Linux toolchain (UBT) | 5.9.0 | [#150](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/150) | modular builds hide functions by default: without `HTN_CORE_API` the editor failed at load with `undefined symbol: htn::DomainBuilder::DomainBuilder(...)` |
| `UnsafeTypeCastWarningLevel` | `CppCompileWarnings` (UBT) | 5.9.0 | [#150](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/150) | off by default even with `BuildSettingsVersion.Latest` (shadowing, `-Wundef` and unreachable code are errors there); `HtnGraphNative` sets it to `Error` |
| `check` macro | `Misc/AssertionMacros.h` | 5.9.0 | [#150](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/150) | function-like, so it expands the core's `ConstraintLogic::check(...)`; `#pragma push_macro("check")`/`#undef`/`pop_macro` around core includes and overrides |
| `UE::FSourceLocation::Current()` | `Misc/SourceLocation.h` | 5.9.0 | [#150](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/150) | `consteval` default argument giving the caller's file (`GetFileName`, full path) and line: the origin of free logic |
| `FName::IsEqual(Other, ENameCase::CaseSensitive)` | `UObject/NameTypes.h` | 5.9.0 | [#150](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/150) | compares display indices under `WITH_CASE_PRESERVING_NAME` (`WITH_EDITORONLY_DATA`); used to record key spellings |
| `-DisableAdaptiveUnity` | command line (UBT) | 5.9.0 | [#150](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/150) | files modified in the working set are built outside the unity file; this flag builds them in it, as CI does after the commit |
| `[[nodiscard]]` on a member of a class template | UBT compile flags (Linux, clang 20.1.8) | 5.9.0 | [#63](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/63) | discarding the result of `THtnEvent::Subscribe` fails the build (`-Werror,-Wunused-result`), not only a warning; checked once with a temporary discarded call, not committed |
| `xIt` in `BEGIN_DEFINE_SPEC` specs | `Misc/AutomationTest.h` | 5.9.0 | [#58](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/58) | an empty function: a disabled case is not registered, so it appears neither in the Session Frontend nor in `index.json` (not even under `notRun`); the conformance runner lists disabled cases and reasons with `AddInfo` from `Fixtures_Disabled_ReportsReasons`, whose `index.json` entries have `event.type` `Info` |
