# HTN Graph Editor

[![Project Status: Concept – Minimal or no implementation has been done yet, or the repository is only intended to be a limited example, demo, or proof-of-concept.](https://www.repostatus.org/badges/latest/concept.svg)](https://www.repostatus.org/#concept)
[![License: Apache-2.0](https://img.shields.io/badge/license-Apache--2.0-blue.svg)](LICENSE)
[![Unity 6000.6.2f1](https://img.shields.io/badge/Unity-6000.6.2f1-000000.svg?logo=unity&logoColor=white)](https://unity.com/)
[![Unreal Engine 5](https://img.shields.io/badge/Unreal%20Engine-5-0E1128.svg?logo=unrealengine&logoColor=white)](https://www.unrealengine.com/)
[![Planned: Godot](https://img.shields.io/badge/planned-Godot%204%20.NET-478CBF.svg?logo=godotengine&logoColor=white)](https://godotengine.org/)
[![Planned: Roblox](https://img.shields.io/badge/planned-Roblox-E2231A.svg?logo=roblox&logoColor=white)](https://create.roblox.com/)
[![HTN Planning](https://img.shields.io/badge/technique-HTN%20Planning-6A5ACD.svg)](https://github.com/AndersonGACFilho/htn-morl-agent)
[![Research: Game AI](https://img.shields.io/badge/research-Game%20AI-8A2BE2.svg)](https://andersongacfilho.github.io/research)
[![Unity tests](https://github.com/AndersonGACFilho/HTN-Graph-Editor/actions/workflows/unity-tests.yml/badge.svg?branch=main)](https://github.com/AndersonGACFilho/HTN-Graph-Editor/actions/workflows/unity-tests.yml)
[![Unreal tests](https://github.com/AndersonGACFilho/HTN-Graph-Editor/actions/workflows/unreal-tests.yml/badge.svg?branch=main)](https://github.com/AndersonGACFilho/HTN-Graph-Editor/actions/workflows/unreal-tests.yml)

An HTN (Hierarchical Task Network) planner and graph editor for NPC behaviour,
built as one engine-neutral core with integrations for Unity and Unreal, and
later Godot and Roblox. Designers build domains as graphs, programmers write the
same domains in code, and both watch a selected NPC plan live in the debugger,
with the reason behind every step.

## Status

**Nothing is implemented yet.** The repository holds an empty Unity project in
`unity/`, the shared folders below, the issue and pull request templates, and the
license. The work is fully specified as issues: each one is the complete
specification of one pull request, ordered in milestones and linked by its
blockers, starting with
[milestone 0](https://github.com/AndersonGACFilho/HTN-Graph-Editor/milestone/1).

## Engines

| Engine | Core | Integration | Arrives in |
|---|---|---|---|
| Unity 6 | C# (`HtnGraph.Runtime`, no engine references) | Embedded UPM package, Graph Toolkit editor | v0.1 |
| Unreal Engine 5 | C++ port (`HtnGraphCore`) | Plugin modules, EdGraph editor, Blueprint, GAS | v0.1, in parallel with Unity |
| Godot 4 (.NET) | The same C# core | Addon with `GraphEdit` editor and a debugger dock | v2.0 |
| Roblox | Luau port | Rojo project and a Studio plugin | v3.0 |

Behavior is specified once, engine-neutral, and every engine passes the same
conformance fixtures. The executable specification is the Python planner of the
research prototype
[htn-morl-agent](https://github.com/AndersonGACFilho/htn-morl-agent).

## Repository layout

```text
unity/          Unity host project; the plugin is the embedded package in unity/Packages/
unreal/         Unreal host project and the HtnGraph plugin (not created yet)
godot/          Godot 4 .NET project and addon reusing the C# core (v2.0, not created yet)
roblox/         Rojo project with the Luau port and the Studio plugin (v3.0, not created yet)
conformance/    Scenarios shared by every engine: schema/ and fixtures/
docs/specs/     Engine-neutral specification, one file per area
docs/adr/       Architecture decision records
learning/       Private submodule: reinforcement and deep learning (not added yet)
.github/        Issue and pull request templates, CI workflows for every engine
```

Open `unity/` (not the repository root) in Unity Hub, with Unity `6000.6.2f1`.
Read [CONTRIBUTING.md](CONTRIBUTING.md) before opening a pull request.

### Unity package

The plugin is the embedded package `unity/Packages/com.andersongacfilho.htn-graph/`,
split into five assemblies that enforce the dependency rules:

```text
Runtime/Core/       HtnGraph.Runtime            engine-agnostic core; references nothing, no UnityEngine or UnityEditor
Runtime/Unity/      HtnGraph.Unity              Unity integration; Runtime and UnityEngine, never UnityEditor
Editor/             HtnGraph.Editor             editor tools; may use everything, excluded from player builds
Tests/EditMode/     HtnGraph.Tests.EditMode     EditMode tests of the three assemblies above
Tests/Conformance/  HtnGraph.Tests.Conformance  conformance runner; sees only HtnGraph.Runtime
```

### Unreal plugin

The plugin is `unreal/Plugins/HtnGraph/`, split into four modules (Unreal Engine 5.9):

```text
Source/HtnGraphCore/    Runtime  C++ mirror of HtnGraph.Runtime; depends only on Core (no UObject, no Engine)
Source/HtnGraph/        Runtime  UObjects, components, assets, Blueprint exposure; never an editor module
Source/HtnGraphEditor/  Editor   EdGraph editor and debugger; never loaded in a game build
Source/HtnGraphTests/   Editor   automation specs only; exports nothing
```

Open `unreal/HtnGraphHost.uproject` with Unreal Engine 5.9 (in Rider, or by building
`HtnGraphHostEditor` and starting the editor).

The public repository builds and runs without `learning/`. The learning module
plugs in only through public extension points: the method selection strategy,
preference sources, the debugger data interface and the experience log.

## Roadmap

| Version | Content |
|---|---|
| v0.1 · Core | Planner with backtracking, two-level plan validation, declared heuristic, events and logging, in Unity and Unreal |
| v0.2 · Complete in code | Partial replanning, replan policy, HDDL import and export, vector cost, optimal search, preference sources |
| v1.0 · Editor | Graph editor, code to graph, runtime debugger with explanations, planning profiler |
| v2.0 · Godot | Godot 4 .NET integration over the C# core |
| v2.1 · Multiplayer | Planning on the authoritative instance in Unity and Unreal |
| v3.0 · Roblox | Luau port and Studio plugin |
| v3.1 · Learning module | Learned method selection conditioned on preferences (private module) |
| v3.2 · Multi-agent | Cooperative, competitive and mixed groups (private module) |

## How the work is organized

- **Issues are specs.** Use the *Spec* template for new work: context, public
  API, behavior rules, errors, divergences from the executable specification,
  acceptance criteria, test plan, files, out of scope, dependencies and
  references.
- **One issue, one pull request.** The pull request meets every acceptance
  criterion, updates `docs/specs`, and records any divergence.
- **Commits** follow `type(scope): imperative summary`, with types `feat`,
  `fix`, `docs`, `refactor`, `test` and `chore`.

## License

[Apache-2.0](LICENSE). The private learning module is licensed separately.
