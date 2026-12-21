# HTN Graph Editor

[![Project Status: Concept – Minimal or no implementation has been done yet, or the repository is only intended to be a limited example, demo, or proof-of-concept.](https://www.repostatus.org/badges/latest/concept.svg)](https://www.repostatus.org/#concept)
[![License: Apache-2.0](https://img.shields.io/badge/license-Apache--2.0-blue.svg)](LICENSE)
[![Unity 6](https://img.shields.io/badge/Unity-6000.6-000000.svg?logo=unity&logoColor=white)](https://unity.com/)
[![Unreal Engine 5](https://img.shields.io/badge/Unreal%20Engine-5-0E1128.svg?logo=unrealengine&logoColor=white)](https://www.unrealengine.com/)
[![Planned: Godot](https://img.shields.io/badge/planned-Godot%204%20.NET-478CBF.svg?logo=godotengine&logoColor=white)](https://godotengine.org/)
[![Planned: Roblox](https://img.shields.io/badge/planned-Roblox-E2231A.svg?logo=roblox&logoColor=white)](https://create.roblox.com/)
[![HTN Planning](https://img.shields.io/badge/technique-HTN%20Planning-6A5ACD.svg)](https://github.com/AndersonGACFilho/htn-morl-agent)
[![Research: Game AI](https://img.shields.io/badge/research-Game%20AI-8A2BE2.svg)](https://andersongacfilho.github.io/research)

An HTN (Hierarchical Task Network) planner and graph editor for NPC behaviour,
built as one engine-neutral core with integrations for Unity and Unreal, and
later Godot and Roblox. Designers build domains as graphs, programmers write the
same domains in code, and both watch a selected NPC plan live in the debugger,
with the reason behind every step.

## Status

**Nothing is implemented yet.** The repository holds an empty Unity project, the
issue and pull request templates, and the license. The work is fully specified
as issues: each one is the complete specification of one pull request, ordered
in milestones and linked by its blockers. Implementation starts with
[milestone 0](https://github.com/AndersonGACFilho/HTN-Graph-Editor/milestone/1),
which moves the Unity project into `unity/` and lays out the shared folders
below.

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

This is the layout milestone 0 creates; today only the Unity project exists, at
the repository root.

```text
unity/          Unity host project; the plugin is the embedded package
                Packages/com.andersongacfilho.htn-graph/
unreal/         Unreal host project and the HtnGraph plugin
godot/          Godot 4 .NET project and addon reusing the C# core (v2.0)
roblox/         Rojo project with the Luau port and the Studio plugin (v3.0)
conformance/    JSON fixtures and schema shared by every engine
docs/specs/     engine-neutral specifications, one per area
docs/adr/       architecture decision records
learning/       private submodule: reinforcement and deep learning
```

The public repository builds and runs without `learning/`. The learning module
plugs in only through public extension points: the method selection strategy,
preference sources, the debugger data interface and the experience log.

## Roadmap

| Version | Content |
|---|---|
| v0.1 · Core | Planner with backtracking, two-level plan validation, declared heuristic, events and logging, in Unity and Unreal |
| v0.2 · Complete in code | Partial replanning, replan policy, HDDL import and export, vector cost, optimal search, preference sources |
| v1.0 · Editor | Graph editor, code to graph, runtime debugger with explanations, planning profiler |
| v1.1 · Learning module | Learned method selection conditioned on preferences (private module) |
| v1.2 · Multi-agent | Cooperative, competitive and mixed groups (private module) |
| v2.0 · Godot | Godot 4 .NET integration over the C# core |
| v2.1 · Multiplayer | Planning on the authoritative instance in Unity and Unreal |
| v3.0 · Roblox | Luau port and Studio plugin |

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
