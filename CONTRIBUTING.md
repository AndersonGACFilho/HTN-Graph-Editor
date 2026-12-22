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

## Continuous integration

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
