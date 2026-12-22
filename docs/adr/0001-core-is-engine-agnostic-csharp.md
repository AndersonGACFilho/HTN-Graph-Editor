# 0001. The core is engine-agnostic C#

Date: 2026-12-22

## Status

Accepted

## Context

The plugin targets Unity first and Unreal in parallel, with one data model shared by both. The
design wants the core testable without a scene, ready for several worlds in one process and for
network authority. Unity's graph API (Graph Toolkit) is young and may change.

## Decision

- The planner, world state, conditions, effects, domain model, execution and events live in
  `HtnGraph.Runtime`, with `noEngineReferences: true`.
- `HtnGraph.Runtime` has no static mutable state.
- Randomness comes only from an injected, seeded `System.Random`.
- Engine-specific code lives in `HtnGraph.Unity` and `HtnGraph.Editor`.
- The Unreal port reimplements the core in C++ from `docs/specs`, and the shared conformance
  fixtures check that both behave the same.

## Consequences

Positive:

- The core runs in plain NUnit EditMode tests, without a scene.
- The same rules port to C++ (and later to Godot and Luau) from engine-neutral specs.

Negative:

- Logging, time and randomness come in through interfaces.
- Unity types such as `Vector3` never appear in core signatures.
- A small amount of adapter code is needed in `HtnGraph.Unity`.

## Alternatives considered

- A core depending on `UnityEngine`: rejected, because it is untestable without the engine and
  blocks the port.
- A native C++ core shared by both engines through a plugin: rejected, because of the build and
  debugging cost in Unity for little gain at this scale.
