# 0002. One native C++ core shared by the engines, with adapters

Date: 2026-12-22

## Status

Accepted (2026-12-22). Supersedes the "native C++ core" rejection in the alternatives of
[0001](0001-core-is-engine-agnostic-csharp.md), which was made without measurements.

## Context

Today the core exists in C# (`HtnGraph.Runtime`, shared by Unity and, from v2.0, by Godot .NET), the
Unreal port is planned as a second implementation in C++ (#60 onward, not started), and Roblox needs a
third one in Luau (v3.0). The conformance fixtures and mirrored tests keep them equal, but every core
feature is written, tested and maintained once per language, and so is everything the learning module
touches: the domain feature encoding, the experience log and the ONNX strategy.

Forces:

- The Unreal C++ core has not started, so the extra cost of a shared core is now mostly the Unity side
  (rewriting the existing C# core behind an adapter). Each core issue done in C# from here raises it.
- The learning module needs one encoding and, ideally, training against the planner the game ships.
  Training runs in Python against the reference planner, and the plugin has logged divergences from it
  (partial replanning, free logic).
- Extension points must stay natural in each engine: actions, free logic (#59), method selection
  strategies and preference sources are written by game developers in C#, Blueprint/C++ or GDScript.

### Measurements

Spike in [`0002-native-core-spike/`](0002-native-core-spike/README.md): the key-door domain of fixture
01 planned from its initial state on an i5-11600K, Arch Linux, .NET 10 (RyuJIT, tiered PGO), g++ 16.
Medians of 5 runs, about ±8% spread. "callback" variants make 1 or all 6 method preconditions free
logic (a C# `Constraint.Custom` or a C# `[UnmanagedCallersOnly]` callback called from C++).

| Path | data ns/plan | 1 callback | 6 callbacks | managed bytes/plan |
|---|---|---|---|---|
| Current C# core, `Planner.Plan` | 1639 | 1604 | 1543 | 3256 |
| Lean C# port of the spike algorithm | 155 | 150 | 156 | 0 |
| Native C++ through P/Invoke | 135 | 151 | 216 | 0 |
| Native C++ only | 118 | 120 | 133 | n/a |

- An empty P/Invoke costs about 6.6 ns and an empty reverse callback about 6.0 ns; a plan call costs
  about 17 ns of interop, and each free-logic callback about 14 ns, because it calls back into native
  code to read the state.
- All paths produce the same plan as the fixture.
- The tenfold gap between the C# core and native comes from the core's design (records, lists,
  string-keyed dictionaries, allocations), not from the language: the lean C# port matches native
  within about 30%. The core also allocates 3256 bytes per plan, against the "no allocation after
  warm-up" invariant if `Plan` counts as a hot path.
- The spike planner omits most of the core (records, events, validation, execution, partial
  replanning, strategies, cost, HDDL), so its numbers are a lower bound for both native and lean C#.
- Unity runs Mono in the editor and IL2CPP in players; Mono is several times slower than .NET 10, so
  managed code and interop are both slower there. Not measured: no Unity build was made.

## Decision

Accepted by the maintainer, with the condition of the Recommendation below (the first native-core
issue proves the Unity side end to end before the C# core is replaced):

1. **Core.** The planner, world state, conditions, effects, domain, validation, execution, events,
   partial replanning, cost, preferences, HDDL and the learning feature encoding move to one library in
   standard C++20 (no engine types), with deterministic floating point (no fast-math) and Python-exact
   arithmetic as specified. The conformance fixtures, `docs/specs` and the divergence log stay the
   contract.
2. **Adapters.**
   - Unreal: a C++ module mapping `FName`/`TArray`/`FHtnError` to the core types, with UObjects,
     components, Blueprint and GAS on top.
   - Godot: a GDExtension in C++ that exposes the core to GDScript directly (C# users reach it through
     the Godot API).
   - Unity: a C ABI with blittable calls and caller-owned buffers, and a C# layer (`HtnGraph.Unity`
     keeps its public API) that interns keys and translates errors.
   - Roblox: unchanged, a hand-written Luau port guided by the fixtures (Roblox cannot load native
     code; a WebAssembly-to-Luau path is recorded below).
3. **Extension points, native or by adapter.** Everything the plugin ships is native: data conditions
   and effects, the built-in strategies (depth-first, seeded random, declared heuristic, cost-ordered,
   the ONNX policy), preference sources (fixed profiles, rules), scalarizers and the tracker. What a user
   writes in the engine's language goes through a callback adapter: free logic (`CallbackConstraint`),
   strategies (`CallbackStrategy`, one crossing per method decision, permutation still verified by the
   core), preference sources (called only when the tracker refreshes) and actions (always on the engine
   side). External signals are plain values written into the core, with no callback. Unreal and Godot
   users may also write free logic and strategies directly in C++.
4. **Learning.** One encoder, one experience log and one strategy for the policy, in the core. The core
   gets Python bindings, so the MO-Gymnasium environment trains against the binary the game ships.
   Whether inference uses ONNX Runtime inside the core or each engine's runtime (Sentis, NNE) is decided
   in the issue that implements the strategy.
   Roblox runs the same trained policies, not a tabular substitute: inference of a small network is
   matrix arithmetic, written in pure Luau. Training stays in Python; the policy is exported as plain
   weights (not ONNX), and its architecture is limited to the operations the Luau runner implements.
   The Luau feature encoder and policy runner mirror the core's and are verified by fixtures (state to
   feature vector; features to method order, with a score tolerance, since Luau computes in double
   precision, and a fixed tie-break). They belong to the learning module (v3.1).
5. **Migration.** Until this ADR is accepted, no Unreal core issue (#60 onward) starts. If accepted:
   the Unreal core issues become the native core issues; the C# core is replaced behind the Unity
   adapter feature by feature, its behavior tests moving to the native core and its API tests staying
   as adapter tests; the Godot issues (#83, #85) switch to GDExtension.

## Consequences

Positive:

- One implementation of every core feature, test and fix for Unity, Unreal and Godot; the fixtures run
  against the same binary everywhere.
- One path for the learning module in Unity, Unreal and Godot, and training against the shipped
  planner removes the class of bugs where a policy behaves differently in one engine.
- Interop is cheap where it happens (tens of nanoseconds per plan), and nothing crosses for domains that
  use only data and built-in strategies.
- The rewrite is the occasion to make planning allocation-free, which the spike shows is achievable.

Negative:

- A native build per Unity platform: Windows x64/arm64 `.dll`, Linux `.so`, a signed and notarized
  macOS universal bundle, Android `.so` per ABI, iOS/tvOS/visionOS static libraries (`__Internal`),
  WebGL through Emscripten, consoles with NDA toolchains, and the same for the Unreal and Godot hosts,
  with CI and packaging for each.
- C# exceptions cannot cross a reverse callback (they crash the process); the core's exact error
  messages become error codes translated by the adapters, and user callbacks must catch everything.
- IL2CPP needs static callbacks (`[MonoPInvokeCallback]` or `[UnmanagedCallersOnly]`, both verified in
  #146); a callback cannot capture state, so the adapter passes a context pointer through each call.
- Debugging and profiling through a native core is harder for Unity developers who do not use C++.
- Roblox keeps a second implementation of the learning path: the feature encoder and a policy runner
  in Luau, kept equal to the core by fixtures, and a policy architecture restricted to what that runner
  supports.
- The existing C# core (about 11.5k lines, 1415 tests) is rewritten; Godot loses source sharing with
  Unity and depends on a GDExtension build.

## Alternatives considered

- **Keep one core per language (status quo of 0001).** No native build matrix and native debugging in
  each engine, but every core and learning feature is written two or three times, and training keeps
  running against a different planner. The spike shows the C# core's speed problem is fixable in C#,
  so performance alone does not force a change.
- **C# everywhere (UnrealSharp or similar in Unreal).** Third-party, without Epic support, uncertain on
  consoles and Fab, and outside Blueprint, GAS and replication integration.
- **Transpiling one core into the other languages.** Fragile, and the generated code is hard to debug
  and to integrate with each engine.
- **WebAssembly to Luau for Roblox** (C++ compiled to WebAssembly, converted with a WebAssembly-to-Luau
  tool such as Wasynth). Would reuse the core in Roblox, but the generated Luau is much slower than
  hand-written Luau, emulates linear memory and is hard to debug; to be measured in its own spike before
  v3.0.
- **Running the planner off-platform for Roblox through `HttpService`.** Server-only, with network
  latency and request limits; unsuitable for per-tick NPC planning.

## Recommendation

The measurements remove the main objection of 0001: interop costs tens of nanoseconds, and nothing
crosses for data-only domains. The remaining cost is engineering (the native build matrix, error codes
across the boundary, the rewrite), paid once, against recurring savings in every core and learning
feature across three engines. Accept, provided a first native-core issue verifies the Unity side
end to end (IL2CPP callbacks, one mobile and one WebGL build) before the C# core is replaced. Whatever
the decision, the 3256 bytes allocated per plan by the current C# core are a separate defect against the
hot-path invariant.

### Verified

First native-core issue (#146, details in [`docs/specs/native.md`](../specs/native.md)):

- `native/` (core, C ABI, tests) builds with CMake on Linux with gcc 16 and clang 23 and plans
  fixture 01 to the fixture's plan and records, with and without a free-logic callback.
- Unity 6000.6.2f1 editor (Mono): the `HtnGraph.Native` adapter plans fixture 01 through the C ABI,
  runs free logic and translates error codes into the C# core's exceptions and messages; an exception
  thrown by free logic is caught in the callback and rethrown after the native call returns.
- IL2CPP: a WebGL player (IL2CPP and the editor's Emscripten 4.0.20) links the static library and
  the proof script, and in a browser plans fixture 01 to the fixture's plan with one free-logic call
  through each callback form.
- Callbacks: `[MonoPInvokeCallback]` and `[UnmanagedCallersOnly]` (with a self-declared attribute,
  Unity's class libraries lack it) both work on Mono and on IL2CPP. The adapter uses
  `[MonoPInvokeCallback]`.
- Android arm64-v8a: build verified (IL2CPP, Gradle). The NDK r27c bundled with the editor builds
  `libhtncore.so` (static libc++, 16 KB-aligned segments); a development APK contains it and
  `libil2cpp.so`, which imports the `htn_*` functions from `htncore` and contains the reverse
  P/Invoke wrappers of both callback forms. Runtime on a device not run: the maintainer accepted
  the build as the proof, no device available.
- Linux x86_64 (#152): built in the manylinux_2_28 container (gcc 14.2.1), the plugin needs glibc
  2.17 symbols at most and only glibc's own libraries (`check_glibc.py --max 2.28`), and the native
  tests pass in the container, inside Steam Linux Runtime sniper 3.0.20261110.268881 and on that
  runtime's own glibc 2.31; the editor EditMode tests pass with it, and a Linux Mono proof player
  logs `HTN native proof OK` inside sniper (Unity 6000.6's own player needs glibc 2.34, above the
  plugin's floor).
- Not verified: a Linux IL2CPP player (no module), and Windows, macOS, iOS and consoles (not
  available on the build host).
