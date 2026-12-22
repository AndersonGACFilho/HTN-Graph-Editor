# Native core spike (ADR 0002)

Question: should the HTN planner core be one native C++ library (standard C++, C ABI)
shared by Unity (P/Invoke) and Unreal (C++ adapter), instead of the C# core plus a
future C++ reimplementation? Spike code and raw numbers for
[ADR 0002](../0002-native-core-shared-by-engines.md); not part of the plugin and not built by CI.

## Layout

- `native/htnspike.h`, `native/htnspike.cpp`: minimal DFS HTN planner behind a C ABI
  (interned int keys, bool/int64/double values, `= != > < >= <=` conditions, `= + -`
  effects, compounds with ordered methods, method-level backtracking with an undo log on
  one state copy, free-logic preconditions through `htn_check_fn` callbacks, plan written
  into a caller buffer). `htn_planner` owns reusable scratch, so planning does not allocate
  after warm-up. Deviation from the brief: `htn_plan` takes an `htn_planner*` (single owner,
  like the C# `Planner`) instead of the shareable `htn_domain*`.
- `native/bench_native.cpp`: native-only benchmark through the same C ABI.
- `dotnet/SpikeBench.csproj`: net10.0 console app that links the real C# core sources from
  `unity/Packages/com.andersongacfilho.htn-graph/Runtime/Core/**/*.cs` (all compile under
  .NET 10, none excluded).
  - `CoreDomain.cs`: key-door domain (fixture 01) built with the C# model constructors, as
    `ScenarioDomainFactory` does.
  - `ManagedSpike.cs`: control experiment, a C# port of `htnspike.cpp` (same data layout,
    no records/events), to separate "C++ vs C#" from "lean algorithm vs full core".
  - `Native.cs`, `NativeDomain.cs`: the P/Invoke adapter (blittable `DllImport`s,
    `[UnmanagedCallersOnly]` callbacks, unmanaged `BoolCheck` user data).
  - `Program.cs`: plan-equality checks and all managed benchmarks.

Variants: `data` (all conditions are data), `callback-one` (the precondition of
`ensure_has_key.acquire_key` is free logic: `Constraint.Custom` in C#, a callback in
native), `callback-all` (all 6 method preconditions are free logic).

## Rebuild and rerun

```bash
./native/build.sh            # or ./native/build.sh clang++ ; prints .so build time
./native/bench_native 2000000
cd dotnet && dotnet build -c Release && dotnet bin/Release/net10.0/SpikeBench.dll 200000
```

The csproj copies `native/libhtnspike.so` next to the managed binary, so build native first.
Each measurement warms up for at least 1.5 s, then reports the best of 5 batches;
allocated bytes come from `GC.GetAllocatedBytesForCurrentThread`. Raw output of the runs
is in `results-*.txt`. Running under `taskset` to one core made the .NET numbers noisier
(JIT and GC threads share the core), so the reported runs are unpinned.
