# Contributing

## Workflow

- Start every change from an issue. The issue body is the spec: public API, behavior rules,
  errors, acceptance criteria, test plan and files.
- Close exactly one issue per pull request.
- Update `docs/specs/<area>.md` with what was built and, when the change differs from the
  executable spec, add a row to `docs/specs/divergences.md` (both maintained by #5).
- Complete every item of the pull request template checklist.

## Branches

- `feature/<issue-number>-<slug>` for new work, `fix/<issue-number>-<slug>` for bug fixes.
- Write the slug in lowercase kebab case, for example `feature/12-world-value`.

## Commits

- Format: `type(scope): imperative summary`, at most 72 characters, present tense.
- Types: `feat`, `fix`, `docs`, `refactor`, `test`, `chore`.
- Scope: the area, such as `world`, `domain`, `planner`, `execution`, `editor`, `ci`.
- Body, when needed: bullets.
- No attribution trailers.

Valid:

```text
feat(world): add WorldValue comparison semantics
fix(planner): keep port order when heuristic scores tie
```

Invalid:

```text
Added world value                       no type or scope, past tense
feat(world): Adds the WorldValue struct with comparison and arithmetic semantics
                                        over 72 characters, capitalized, not imperative
```

## Code

- Write everything in English.
- Use C# 9.
- Put one public type per file; the file name equals the type name.
- Follow the naming rules in `.editorconfig`: PascalCase types and members, `I` prefix on
  interfaces, `_camelCase` private and internal fields, PascalCase private static readonly
  fields, camelCase parameters and locals, `T` prefix on type parameters.
- Place `using` directives inside the namespace block. The type `Domain` lives in the namespace
  `HtnGraph.Domain`, so inside any `HtnGraph.*` namespace a `using` outside the block makes the
  simple name `Domain` resolve to the namespace instead of the type (error CS0118).
- Give every public member an XML doc comment: a one-line `<summary>`, and `<param>`,
  `<returns>` or `<exception>` only when they are not obvious.
- Do not write comments that restate the code.
- Do not leave `TODO` comments; open an issue instead.
- Do not commit commented-out code.
- Prefer immutable value objects.
- Keep `HtnGraph.Runtime` free of static mutable state.
- Draw randomness only from an injected, seeded `System.Random`.
- Never reference `UnityEngine` from `HtnGraph.Runtime`.
- Model strategies, policies and sinks as interfaces injected through constructors.

## Tests

- Write NUnit EditMode tests through the Unity Test Framework.
- Name tests `Subject_Condition_ExpectedResult`.
- Make one assertion per test.
- Put each test in the folder that mirrors its production folder (`Runtime/Core/World/` is
  tested in `Tests/EditMode/World/`).
- Load conformance fixtures from `conformance/fixtures/` at the repository root (owned by #6).

## Unreal

These rules apply to `unreal/`; `.editorconfig` (tabs) and `unreal/.clang-format` set the layout.
`unreal/.clang-format` only approximates the Unreal coding standard (Epic publishes no official
configuration); review is authoritative.

- **Naming.** The rules of `docs/specs/unreal.md`: `F`, `U`, `A`, `E`, `I` and `T` prefixes plus
  `Htn` (`FHtnWorldValue`, `UHtnAgentComponent`, `EHtnTaskStatus`); booleans `bName`; PascalCase
  everywhere; no abbreviations beyond universal ones (`Num`, `Id`; `BP` is not used in type names).
- **Errors.** No C++ exceptions and no RTTI. Data-dependent failures return
  `TValueOrError<T, FHtnError>` (aliases `THtnResult<T>` and `FHtnVoidResult`, #60) with the C#
  exception's message; programming errors (null where a reference was required, an enum value out
  of range, a lifecycle misuse) use `checkf` with that message. A function never both returns an
  error and asserts for the same condition.
- **Headers.** `#pragma once`; include what you use (`IWYUSupport = IWYUSupport.Full` in every
  plugin `Build.cs`); in UObject headers the `.generated.h` include is the last include; forward
  declare types used only by pointer or reference.
- **UObjects.** `UPROPERTY` object references use `TObjectPtr<T>`; every `UFUNCTION` and
  `UPROPERTY` exposed to Blueprint has a `Category` starting with `"HTN"` and a tooltip from its doc
  comment; Blueprint-visible enums mirror the core enums and never replace them.
- **Comments.** Every public type and member has a one-line `/** ... */` summary; `@param` and
  `@return` only when not obvious; no comment restating code; no `TODO`.
- **State.** No mutable static or global variables in `HtnGraphCore` and `HtnGraph` (PIE runs server
  and clients as separate worlds in one process). Allowed: `const`/`constexpr` statics,
  function-local `static const` values, and engine registration objects the engine requires to be
  static, each preceded by `// Engine registration: immutable after static initialization.`
  `unreal/Tools/check_no_mutable_statics.sh` reports violations (`file:line: mutable static`, exit 1).
- **Randomness.** Only `FRandomStream` instances seeded per agent; never `FMath::Rand` or
  `FMath::FRand` in `HtnGraphCore` or agent logic.
- **Tests.** Automation Specs, one expectation per `It`, named `Subject_Condition_ExpectedResult`
  (`docs/specs/unreal.md`, rule 6). Behavior is tested once in `native/tests`; Unreal specs test the
  adapter over the native core, and every adapter or API test of an engine has a same-named test in
  the other engines' adapters where the API exists (behavior tests are not mirrored).
- **Native core.** `HtnGraphNative/Public` and `Private` are a copy of `native/core`: change
  `native/core`, then run `python3 unreal/Tools/sync_native.py` (`--check` lists stale files and
  exits 1). Core headers are included only by `HtnGraphCore`, through `Private/Native/HtnNativeCore.h`.

## Enforcement

- **IDE.** Rider and Visual Studio read `.editorconfig` and report the naming, `using`
  placement, namespace, braces, `readonly`, unused `using` (IDE0005), unused member (IDE0051,
  IDE0052), unused parameter (IDE0060) and missing XML comment (CS1591) rules as warnings
  while you type. `dotnet build` with `EnforceCodeStyleInBuild` reports the same diagnostics;
  the naming rules need the explicit `dotnet_diagnostic.IDE1006.severity` line to show up
  outside the IDE.
- **Unity compiler.** Unity `6000.6.2f1` does not apply `.editorconfig` severities to compiler
  diagnostics. With `dotnet_diagnostic.CS0168.severity = error`, an unused local stayed a
  warning whether the `.editorconfig` sat at the repository root, at the Unity project root or
  beside the assembly definition. Unity also does not report CS1591, because it does not
  generate XML documentation. The
  [Unity manual](https://docs.unity.com/en-us/engine/6000.6/manual/programming-environment/script-compilation/roslyn-analyzers/analyzer-scope-and-diagnostics)
  describes `.editorconfig` severities for Roslyn analyzer diagnostics only. Unity reports
  compiler warnings at their default severity; the package must compile with zero warnings.
- **Reviewers.** Check by hand what no tool enforces: one public type per file, XML docs on
  public members, no `TODO` or commented-out code, test names and one assertion per test, no
  static mutable state in `HtnGraph.Runtime`, seeded randomness, and the commit and branch
  formats.

## Pre-commit hooks

`.pre-commit-config.yaml` runs local checks before every commit and on every commit message. All
hooks are `repo: local`: nothing is downloaded, every tool comes from your machine (`python3`,
`clang-format`, `dotnet`, `cmake`). The hook logic lives in `tools/hooks/` (Python standard library
only, tests in `tools/hooks/tests/`).

- **Install** (once per clone, needs [pre-commit](https://pre-commit.com) 3.2 or later):

  ```bash
  pre-commit install --hook-type pre-commit --hook-type commit-msg
  ```

  Only the `pre-commit` and `commit-msg` hooks are installed; the Git LFS `pre-push` hook stays as
  it is. Run everything by hand with `pre-commit run --all-files`.
- **Tools.** `clang-format` with the major version pinned in the config (`--major` of the
  `clang-format` hook), the .NET SDK (`dotnet format`), CMake for `native/`. A missing tool fails
  its hook with `<hook-id>: <tool> not found`.
- **Output.** Every finding reads `<path>:<line>: <hook-id>: <problem>` (no line for whole-file
  findings).

| Hook | Checks |
| --- | --- |
| `file-hygiene` | Trailing whitespace (Markdown hard breaks allowed), final newline, LF endings unless `.gitattributes` says otherwise, merge-conflict markers, files over 5 MB outside Git LFS, JSON and YAML syntax (YAML only when PyYAML is importable). Unity-serialized files skip the whitespace checks. |
| `unity-meta` | Under `unity/Assets/` and the package folder: every file and folder has a `.meta`, no `.meta` is orphaned, no two share a `guid`. |
| `clang-format` | C++ under `native/` and `unreal/` matches the nearest `.clang-format`. |
| `dotnet-whitespace` | `dotnet format whitespace --folder --verify-no-changes` on staged C# (honours `.editorconfig`). |
| `csharp-conventions` | No `TODO`/`FIXME`/`HACK`/`XXX`; block-scoped namespaces with `using` inside; one public top-level type named after the file; XML `<summary>` or `<inheritdoc/>` on public and protected members of the package's `Runtime/` and `Editor/`; in `Runtime/Core/` no `.Sort(`, no mutable static field, no `UnityEngine`/`UnityEditor`; in `Runtime/Unity/` no `UnityEditor`. |
| `hardcoded-secrets` | Private keys, GitHub, AWS and Slack tokens, Unity license files, a literal of 8+ characters assigned to a password, secret, token or API key name. The value is never printed. |
| `hardcoded-paths` | Machine-specific absolute paths: home folders, mounted drives, temporary assistant folders, Windows drive letters. Generic locations (`~`, `$HOME`, `/opt`, `/usr`, `/snap`) are fine. |
| `hardcoded-ids` | Added lines of C# under `unity/Assets/Demo/` and `Runtime/Unity/`: a stable-ID string literal containing `_` or `.` outside a constants class (a type ending with `Facts`, `Ids`, `Keys` or `Names`). Tests and conformance code are excluded. |
| `magic-numbers` | Added lines of C# under the package's `Runtime/` and `unity/Assets/Demo/`: numeric literals other than 0, 1, -1 and 2 outside `const` and `static readonly` fields, enum members, default parameter values and attribute arguments. Tests are excluded. |
| `no-attribution` | Assistant attribution in any text file: co-author trailers naming an assistant, generated-with footers, assistant tool names, phrases calling the code machine-written. Product terms (game AI, AI director, RL, LLM authoring) are fine. |
| `unreal-mutable-statics` | `unreal/Tools/check_no_mutable_statics.sh` (over `HtnGraphNative`, `HtnGraphCore` and `HtnGraph`) when a file under `unreal/Plugins/` is staged. |
| `unreal-native-sync` | When a file under `native/core/`, `native/.clang-format` or `unreal/Plugins/HtnGraph/Source/HtnGraphNative/` is staged: `unreal/Tools/sync_native.py --check` (the Unreal copy equals `native/core`). |
| `unreal-tool-tests` | When a file under `unreal/Tools/` is staged: `python3 -I -m unittest discover unreal/Tools/tests`. |
| `fixture-ids` | A staged conformance fixture's `id` equals its file name and matches the pattern of `docs/specs/conformance.md`. |
| `native-tests` | When a file under `native/` is staged: configures, builds (warnings as errors) and runs the native tests in `native/build-pre-commit/`. |
| `native-glibc` | A staged `Plugins/Linux/**/*.so`: `native/tools/check_glibc.py --max 2.28` (no `GLIBC_x.y` symbol above 2.28, no shared library outside glibc's own); needs `readelf` (binutils). It prints the script's own messages (`<binary>: GLIBC_<x.y> required by <symbol> exceeds 2.28`, `<binary>: unexpected dependency <soname>`). |
| `native-tool-tests` | When a file under `native/tools/` is staged: `python3 -I -m unittest discover native/tools/tests`. |
| `hook-tests` | When a file under `tools/hooks/` is staged: `python3 -I -m unittest discover tools/hooks/tests`. |
| `commit-message` | (`commit-msg` stage) The subject is `type(scope): summary` or `type: summary` with a type from [Commits](#commits), at most 72 characters (`Merge ...`, `Revert "..."`, `fixup!` and `squash!` pass); the whole message goes through the `no-attribution` patterns. |
| `unity-editmode` | (`manual` stage) The EditMode suite, headless. |

- **Hardcoded IDs and magic numbers** look only at the lines a commit adds (the staged lines
  locally, the pull request's lines in CI). Existing code is not reported until it is touched.
- **Exceptions.** Mark an intended exception on the same line with the hook ID and a reason:
  `// hook-allow: magic-numbers <reason>` in C# and C++, `# hook-allow: <hook-id> <reason>` in
  YAML, Python and shell. A marker without a reason is itself a finding. Path exclusions live in
  `.pre-commit-config.yaml`, each with a comment giving its reason, never in the scripts.
- **Unity tests.** `unity-editmode` runs only on request, with the editor executable in
  `UNITY_EDITOR` (the repository holds no default path) and the editor closed (it fails with
  "Close the Unity editor first" while `unity/Temp/UnityLockfile` is locked):

  ```bash
  UNITY_EDITOR=<path to the Unity executable> pre-commit run unity-editmode --hook-stage manual
  ```
- **Skipping.** `git commit --no-verify` and `SKIP=<hook-id> git commit` exist for emergencies;
  justify every use in the pull request description. CI runs the same hooks, so a skipped finding
  still fails the `Lint` workflow.

## Continuous integration

The `Lint` workflow (`.github/workflows/lint.yml`) runs on every pull request and on pushes to
`main`: `pre-commit run --from-ref <base> --to-ref HEAD` over the changed files (without
`native-tests` and `unity-editmode`, which have their own workflows) and the `commit-message` check
on every commit of the pull request. It installs `pre-commit` and the pinned `clang-format` with pip
and sets up .NET.

The `Unity tests` workflow (`.github/workflows/unity-tests.yml`) runs every EditMode test of
`unity/` on pull requests and on pushes to `main` that touch `unity/**`, `conformance/**` or the
workflow itself, and publishes the "EditMode test results" check and the
`editmode-test-results` artifact.

- **Secrets.** Add them under the repository's Settings → Secrets and variables → Actions:
  - `UNITY_LICENSE`: the contents of the Unity license file (`.ulf`).
  - `UNITY_EMAIL`: the email of the Unity account that owns the license.
  - `UNITY_PASSWORD`: the password of that account.

  Get the license file by following the
  [game-ci activation guide](https://game.ci/docs/github/activation) for Unity Personal or Pro.
- **Forks.** Pull requests from forks get no secrets, so the job skips the Unity tests with a
  notice and succeeds; this is by design.
- **Locally.** Run the same tests in the editor: Window → General → Test Runner, EditMode tab,
  Run All.

## Unreal continuous integration

The `Unreal tests` workflow (`.github/workflows/unreal-tests.yml`) runs on pull requests and pushes to
`main` that touch `unreal/**`, `conformance/**` or the workflow, and on demand. Unreal Engine is not
available on GitHub-hosted runners, so the build runs on a self-hosted runner and is gated:

- **Gate.** Without the repository variable `UNREAL_CI_ENABLED` set to `true` (Settings → Secrets and
  variables → Actions → Variables), only the `gate` job runs and succeeds with the notice "Unreal tests
  skipped: no Unreal runner is configured".
- **Runner.** Register a self-hosted runner (Settings → Actions → Runners → New self-hosted runner)
  with the labels `self-hosted` and `unreal`, on a machine with the pinned engine (Unreal Engine 5.9,
  installed or built from source). Set the environment variable `UE_ROOT` on the runner to the engine
  root (the folder that contains `Engine/`).
- **Forks.** The repository is public, so the gate never enables the automation job for a pull
  request from a fork (it logs "pull requests from forks never run on the self-hosted runner"); only
  pushes to `main`, manual runs and pull requests from branches of this repository reach the runner.
  Also keep the repository setting "Require approval for all outside collaborators" (Settings →
  Actions → General) as a second barrier.
- **Steps.** The native core copy check (`sync_native.py --check`), the mutable-static check, the
  editor build, the automation run and a report check that fails when `automation-report/index.json`
  is missing or lists a failed test (or none passed); the report is uploaded as the
  `unreal-automation-report` artifact (14 days).
- **Locally.** Session Frontend → Automation, filter `HtnGraph`; or the command recorded in
  `docs/specs/unreal.md`.

