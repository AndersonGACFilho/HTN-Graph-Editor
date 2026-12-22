# Unreal

> **Engine: Unreal.** Engine-specific conventions of the Unreal port; behavior lives in the area files.

## Scope

The Unreal host project and the `HtnGraph` plugin (#56): the pinned engine version, the module map,
the naming rules every Unreal issue follows, the error model summary, the test conventions and the
engine APIs verified against the pinned version.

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
| `HtnGraphCore` | Runtime | `Core` | none | C++ mirror of `HtnGraph.Runtime`; no `UObject`, no `CoreUObject`, no `Engine` |
| `HtnGraph` | Runtime | `Core`, `CoreUObject`, `Engine`, `HtnGraphCore` | none yet | UObjects, components, assets, Blueprint exposure, Visual Logger |
| `HtnGraphEditor` | Editor | `Core`, `CoreUObject`, `Engine`, `HtnGraphCore`, `HtnGraph` | `UnrealEd`, `Slate`, `SlateCore` | EdGraph editor and debugger; never loaded in a game build |
| `HtnGraphTests` | Editor | none | `Core`, `CoreUObject`, `Engine`, `HtnGraphCore`, `HtnGraph`, `HtnGraphEditor`, `Json` | automation specs only; exports nothing; `Json` for the conformance runner (#58) |

1. Each module has a `Build.cs` (`PCHUsageMode.UseExplicitOrSharedPCHs`) and a module `.cpp` with
   `IMPLEMENT_MODULE(FDefaultModuleImpl, <Module>)`; all load in the `Default` phase. The public API is
   exported with `HTNGRAPHCORE_API`, `HTNGRAPH_API` and `HTNGRAPHEDITOR_API`.
2. Folders: `Public/` and `Private/` per module (`HtnGraphTests` only `Private/`); area subfolders
   mirror the Unity core (`World`, `Conditions`, `Effects`, `Domain`, `Planning`, `Execution`,
   `Events`, `Diagnostics`) and are created by the issue that adds their first file. Tests mirror
   production paths under `HtnGraphTests/Private/` with a top folder per module: `Core/`,
   `Runtime/`, `Editor/`, `Conformance/`.
3. No module enables exceptions or RTTI; errors are values (#60, `FHtnError` and `THtnResult<T>`),
   and programming errors use `checkf`.
4. `HtnGraphCore` includes only `Core` headers and its own; `HtnGraph` never depends on an editor
   module; `HtnGraphEditor` and `HtnGraphTests` are absent from game builds.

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
   Each `It` is named exactly as the mirrored C# test (`Subject_Condition_ExpectedResult`) and holds
   one expectation; no `Describe` blocks unless an issue says so. The engine joins the spec name and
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

## Errors

None (no behavior). The error model is defined by #60.

## Divergences

None.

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
| `xIt` in `BEGIN_DEFINE_SPEC` specs | `Misc/AutomationTest.h` | 5.9.0 | [#58](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/58) | an empty function: a disabled case is not registered, so it appears neither in the Session Frontend nor in `index.json` (not even under `notRun`); the conformance runner lists disabled cases and reasons with `AddInfo` from `Fixtures_Disabled_ReportsReasons`, whose `index.json` entries have `event.type` `Info` |
