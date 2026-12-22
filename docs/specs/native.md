# Native core

## Scope

The skeleton of the native C++ core decided in [ADR 0002](../adr/0002-native-core-shared-by-engines.md)
and its Unity proof (#146), and the glibc floor of its Linux binaries (#152): the `native/` layout and CMake build, a world state with an undo log,
data conditions and effects, a depth-first planner with method backtracking, free-logic
preconditions through a C callback, the C ABI, the C# adapter assembly `HtnGraph.Native`, and the
per-platform build matrix with what was verified. It covers exactly what conformance fixture
`01-key-door-single-plan` needs to plan. The full core (#60 onward), replacing the C# core, and the
Unreal and Godot adapters are out of scope.

## Concepts

- **Core**: `native/core/`, namespace `htn`, standard C++20 and the standard library only, no
  engine types. It never throws: every failure is a `Status` plus an `ErrorInfo`.
- **C ABI**: `native/capi/`, the `extern "C"` functions of `htn/htn.h` (prefix `htn_`) over the
  core. Engines that cannot link C++ directly (Unity) use it.
- **Adapter**: engine code over the ABI that interns names, owns handles and turns error codes into
  the engine's errors. For Unity: the assembly `HtnGraph.Native`.
- **Handle**: an opaque pointer to a domain, state or planner, created and destroyed through the ABI.
- **Interned key**: a world state key name mapped once, in the domain, to a dense `int32` id; states
  and conditions use only the id.
- **Free logic**: a method precondition written in the engine's language and called back by the
  core (`htn_check_fn`).
- **Call context**: a pointer given to one plan call and passed to every free-logic callback of that
  call; adapters use it to route a caught exception back to the planner that is planning.

```text
native/
  CMakeLists.txt          targets htn_core, htncore_static, htncore; options below
  core/include/htn/       status.hpp value.hpp world_state.hpp conditions.hpp domain.hpp planner.hpp
  core/src/               one .cpp per header
  capi/include/htn/htn.h  the C ABI
  capi/src/htn_capi.cpp
  tests/                  self-contained runner (test_framework.hpp), one executable htn_tests
  tools/build_unity_plugins.sh   all Unity plugin binaries
  tools/build_linux_release.sh   the Linux binary, in the manylinux_2_28 container
  tools/check_glibc.py           glibc floor check of a Linux binary; tests in tools/tests/
```

## Behavior

### Build

1. CMake 3.20+, C++20, no compiler extensions, hidden symbol visibility, `-fno-fast-math`, and
   `-Wall -Wextra -Wpedantic -Wshadow -Wconversion -Wsign-conversion` (`/W4 /fp:precise` on MSVC).
   `HTN_WARNINGS_AS_ERRORS=ON` turns warnings into errors (CI and the plugin script set it).
2. Targets: `htn_core` (static, the core alone, for C++ adapters), `htncore_static` (static, C ABI
   and core in one archive, defines `HTN_STATIC`; for platforms that link plugins statically and
   for the tests) and `htncore` (shared, only the `htn_*` symbols exported; on Linux with gcc it
   links libstdc++ and libgcc statically and hides their symbols, so the `.so` is one
   self-contained file; on Android it hides the symbols of the static libc++ the same way and
   links with 16 KB pages, `-Wl,-z,max-page-size=16384`). Options: `HTN_BUILD_SHARED` (on),
   `HTN_BUILD_TESTS` (on).
3. The core has no mutable static or global state; tests may (the case registry).
4. `native/tests` builds one executable, `htn_tests` (registered with CTest), from a minimal runner
   with no third-party code. `htn_tests <filter>` runs the cases whose name contains the filter.
   Fixture 01 is transcribed by hand into `tests/capi_tests.cpp` (domain, plan and records); a JSON
   loader belongs to the native conformance runner that replaces the C# one, not to this skeleton.
   `tests/c_header_check.c` compiles `htn.h` as C99.

### World state

5. Values are Bool, Int (64-bit) and Float (double), with the kind codes of `WorldValueKind`
   (0, 1, 2). String is not in the core yet. Equality: Bool equals only Bool; numbers compare by
   value, Int against Float exactly (no rounding of the Int), so `1 = 1.0` holds; NaN is unordered.
6. Keys are interned in the domain; interning a name twice returns the same id. A state is created
   for a domain with one slot per interned key, every key missing.
7. `set` is the only write path and bumps a version counter. While a trial is open every write is
   logged; rolling a trial back undoes every write since it opened, those of committed inner trials
   included; committing keeps the writes for an outer trial to undo.

### Conditions and effects

8. Condition operators `=`, `!=`, `>`, `<`, `>=`, `<=` with the codes of `ConditionOperator`. A
   missing key fails the condition. An ordering operator on a non-number is a type error.
9. Effect operators Set, Add and Subtract, with the codes of `EffectOperator` (0 to 2); the other
   codes of that enum are reported as unsupported. Arithmetic on a missing key starts from the
   effect's default, or fails with a missing-key error. Int with Int stays Int and fails on 64-bit
   overflow; any Float operand gives Float. Bool is never a number.

### Domain

10. Task IDs are `[a-z][a-z0-9_]*` segments separated by `/`; a method ID is `<compound ID>.<segment>`
    and its prefix must be the ID of the compound it is added to. IDs are unique across tasks and
    across methods (a primitive and a compound never share an ID, as in the fixture format).
11. A method's preconditions are data conditions and free logic, evaluated in declaration order;
    the first one that does not hold makes the method infeasible.
12. The domain is built by one owner and frozen by the first `htn_state_create` or
    `htn_planner_create`; every later construction call fails with `HTN_ERR_FROZEN`. A frozen domain
    is read-only and may be shared by planners on any thread.

### Planner

13. A plan call copies the given state once into the planner's simulated state and never writes the
    given state. Roots are planned in order at depth 0; when one fails, planning stops, the result
    keeps the planned prefix, and the planned-root count says how many roots planned
    ([planning](planning.md) rules 11 to 13).
14. For each compound, the feasible methods are collected first, then tried in port order
    (depth-first). Each attempt opens a trial; a failed subtask rolls the trial back and truncates
    the plan and the records to their lengths before the attempt; a successful method appends its
    record `{method, compound, start, end, depth}` after its subtasks' records (post-order).
    Fixture 01 gives `[go_to_key, pickup_key, go_to_door, open_door, go_to_goal]` with the records
    `ensure_has_key.acquire_key [0,2) 1`, `ensure_door_open.open_door [2,4) 1`,
    `escape.prepare_and_exit [0,5) 0` ([planning](planning.md) rules 18 to 21).
15. A compound at a depth equal to or above the depth limit fails without being expanded; the limit
    lies in `[1, 1024]`, default 64 ([planning](planning.md) rule 25).
16. An error from a condition, an effect or a callback aborts the call; the result is then empty and
    the given state untouched. Planning from inside the planner's own plan call (from a callback)
    fails with `HTN_ERR_REENTRANT`.
17. The planner owns its buffers (simulated state, undo log, plan, records, feasible-method stack)
    and reuses them, so planning does not allocate after warm-up. Not yet enforced by a test.

### C ABI

18. Every argument is blittable: integers, doubles, pointers and plain structs passed by pointer.
    `htn_value` is 16 bytes (`kind`, `reserved`, union of `int64 i` for Bool and Int and `double f`),
    `htn_record` 24 bytes, `htn_error` 48 bytes; the C++ side asserts these sizes.
19. Buffers belong to the caller. `htn_planner_tasks` and `htn_planner_records` take a capacity,
    always write the full count, and return `HTN_ERR_CAPACITY` when the buffer is too small. IDs and
    key names are null-terminated UTF-8, copied by the core.
20. Every fallible function returns an `int32_t` status: `HTN_OK` (0), `HTN_NO_PLAN` (1) or a
    negative `HTN_ERR_*`. `htn_domain_last_error` and `htn_planner_last_error` return the details of
    the last failure of that handle. No C++ exception crosses the boundary: built with exceptions,
    every entry point catches; built without (WebGL), allocation failure aborts.
21. Domains are single-owner until frozen; states and planners are single-owner. A domain must
    outlive its states and planners. `htn_abi_version` returns `HTN_ABI_VERSION` (1).

### Callbacks

22. `htn_check_fn(const htn_state* state, void* user, void* context)` returns 1 when satisfied, 0
    when not, and a negative value to abort the plan call with `HTN_ERR_CALLBACK` (the value is in
    `htn_error.a`, the method in `htn_error.element`). It may only read `state` through
    `htn_state_get`, receives the `user` pointer given at registration and the `context` given to
    `htn_plan`, and must not unwind: an engine exception never crosses it.
23. The C# adapter registers one static entry point for every managed free logic, with a
    `GCHandle` to the managed check as `user`. The entry point catches every exception, stores it
    in the calling planner's sink (reached through `context`) and returns -1; after the native call
    returns, `NativePlanner.Plan` rethrows that same exception object with its original stack.

### C# adapter

24. `HtnGraph.Native` references `HtnGraph.Runtime` (for `WorldValue`, the operators and the core's
    exception types) and `UnityEngine` (for `AOT.MonoPInvokeCallbackAttribute`). Public types:
    `HtnNative` (the P/Invoke bindings, PascalCase names with the C entry points), the blittable
    mirrors `HtnNativeValue`, `HtnNativeRecord`, `HtnNativeError`, the enum `HtnNativeStatus`, and
    the wrappers `NativeDomain`, `NativeWorldState`, `NativePlanner`, `NativeStateView`,
    `NativeDecomposition`. The wrappers are `IDisposable`; a domain refuses to dispose while one of
    its states or planners is alive.
25. The adapter translates codes into the C# core's exceptions and messages (Errors below), so
    callers of the C# core and of the native core see the same contract.

### Linux binaries

26. Every Linux binary of the core (the Unity plugin now; the Python wheels and any other prebuilt
    later) is built in the `manylinux_2_28` x86_64 container (AlmaLinux 8, glibc 2.28, a GCC
    toolset with C++20), with libstdc++ and libgcc linked statically. It then needs glibc 2.28 or
    newer and nothing else from the system, which covers the Steam Linux Runtime 3.0 "sniper"
    (glibc 2.31; Linux games on Steam and the Steam Deck), Ubuntu 20.04+, Debian 11+ and RHEL 8+.
    The image is pinned by digest, in `native/tools/build_linux_release.sh` and in CI. Unreal does
    not use it: UBT compiles the sources with its own toolchain.
27. `native/tools/check_glibc.py <binary>... --max <x.y>` (Python 3, standard library; reads
    `readelf -d --dyn-syms -W` in the C locale) fails when an undefined symbol needs a
    `GLIBC_x.y` above the maximum (a non-numeric version such as `GLIBC_PRIVATE` counts as above),
    or when the binary needs a shared library other than `libc.so.6`, `libm.so.6`, `libdl.so.2`,
    `libpthread.so.0`, `librt.so.1` and the dynamic loader (`ld-linux*.so.*`). CI checks the binary
    it builds and the committed plugin with `--max 2.28`; the `native-glibc` pre-commit hook checks a
    staged `Plugins/Linux/**/*.so`.

## Errors

| Code | Value | Meaning | Adapter throws |
|---|---|---|---|
| `HTN_ERR_ARGUMENT` | -1 | null handle, id out of range, invalid operator or kind | `ArgumentException` (`ArgumentOutOfRangeException` for an unknown key in `NativeWorldState.Set` or a depth limit outside `[1, 1024]`) |
| `HTN_ERR_CAPACITY` | -2 | caller buffer too small | handled inside the adapter (buffer grows) |
| `HTN_ERR_INVALID_ID` | -3 | ID breaks rule 10 | `DomainDefinitionException`: `Invalid task ID '<id>': expected lowercase letters, digits and underscores, segments separated by '/'` or `Invalid method ID '<id>': expected compound.method in lowercase letters, digits and underscores` |
| `HTN_ERR_DUPLICATE_ID` | -4 | ID already declared | `DomainDefinitionException`: `Duplicate <primitive\|compound\|method> ID '<id>'` |
| `HTN_ERR_TYPE` | -5 | operator on a kind it does not accept | `WorldValueException`: `Operator '<op>' requires numeric values. Got <Kind> and <Kind>.` |
| `HTN_ERR_MISSING_KEY` | -6 | arithmetic on a missing key without a default | `MissingWorldKeyException(key, op)`: `Cannot apply operator '<op>' to missing world state key '<key>' without a Default.` |
| `HTN_ERR_OVERFLOW` | -7 | Int result outside 64 bits | `OverflowException`: `Operator '<op>' overflows a 64-bit integer: <a> <op> <b>.` |
| `HTN_ERR_CALLBACK` | -8 | free logic returned a negative value | the exception the managed check threw, unchanged; otherwise `InvalidOperationException`: `Free logic of method '<id>' failed with code <n>.` |
| `HTN_ERR_OUT_OF_MEMORY` | -9 | allocation failed | `OutOfMemoryException` |
| `HTN_ERR_FROZEN` | -10 | construction after freezing | `InvalidOperationException`: `The builder has already built its domain` |
| `HTN_ERR_UNSUPPORTED` | -11 | not in the skeleton (effect operators beyond Subtract) | `NotSupportedException`; a String value throws it before any native call |
| `HTN_ERR_REENTRANT` | -12 | plan call from inside the same planner's plan call | `InvalidOperationException`: `Planner.Plan is not reentrant.` |

Messages in the table are the C# core's own, built by the same code or compared against it in
`Tests/EditMode/Native/`.

Build tools (exit code 1 each):

- `build_linux_release.sh` without podman or docker: `build_linux_release.sh: podman or docker not found`.
- `check_glibc.py`, one line per problem: `<binary>: GLIBC_<x.y> required by <symbol> exceeds <max>`
  and `<binary>: unexpected dependency <soname>`; without `readelf`: `check_glibc.py: readelf not found`.

## Divergences

None from the spec. The skeleton lacks features the C# core has (String values, the effect
operators beyond Subtract, invariants, candidates and failed lists in records, strategies, events);
they arrive with the native-core issues from #60 onward.

## Engine notes

### Unity

**Layout.** The adapter is `Runtime/Native/` (`HtnGraph.Native`), its tests
`Tests/EditMode/Native/` (the test assembly references `HtnGraph.Native` and allows unsafe code for
the function-pointer test). The binaries are package plugins, rebuilt with
`native/tools/build_unity_plugins.sh <Unity editor folder> [build folder]`:

| File | Import settings |
|---|---|
| `Plugins/Linux/x86_64/libhtncore.so` | Editor (Linux, x86_64) and Standalone Linux64 (x86_64) only |
| `Plugins/Android/arm64-v8a/libhtncore.so` | Android only, CPU ARM64 (Unity marks it `Is16KbAligned`) |
| `Plugins/WebGL/libhtncore.a` | WebGL only |

`HtnNative` imports `"htncore"`, or `"__Internal"` when `UNITY_WEBGL` or `UNITY_IOS` is defined
outside the editor (statically linked plugins). Android loads `libhtncore.so` from the APK, so it
uses `"htncore"`.

**Callback attributes** (Unity 6000.6.2f1):

- `[MonoPInvokeCallback]` on a static method, passed as `Marshal.GetFunctionPointerForDelegate` of a
  delegate kept in a static field: works on Mono (editor) and IL2CPP (WebGL build). The adapter uses
  it, because it is Unity's documented form and needs no unsafe code.
- `[UnmanagedCallersOnly]` with a `delegate* unmanaged[Cdecl]` pointer: Unity's class libraries do
  not contain the attribute, but declaring
  `System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute` in the calling assembly is enough.
  On Mono it compiles and runs, also when native code calls it from a thread Mono never saw
  (the callback allocated, forced a GC and threw and caught an exception there), so Mono generates
  the native-to-managed wrapper. On IL2CPP the WebGL build compiles such a method as a native entry
  point: in the development `.wasm` it takes the three C arguments with no hidden `MethodInfo*`,
  attaches the thread (`ScopedThreadAttacher`) and sits in the indirect-call table, exactly like the
  `ReversePInvokeWrapper_FreeLogicCallbacks_Check` that IL2CPP generates for the
  `[MonoPInvokeCallback]` method. Kept as an option for later (no delegate; needs unsafe code and
  the self-declared attribute), not used by the adapter.

**Platform matrix** (Linux host, Arch, gcc 16, clang 23, Unity 6000.6.2f1 with Linux Mono, WebGL
and Android modules; the Linux binary built in the manylinux_2_28 container with gcc 14.2.1):

| Platform | Binary and toolchain | Status |
|---|---|---|
| Linux x86_64 editor, Mono | `libhtncore.so` (Linux x86_64: glibc ≥ 2.28, built in manylinux_2_28; gcc-toolset-14, Release, static libstdc++ and libgcc, stripped, about 180 KB; highest symbol version `GLIBC_2.17`; needs only `libc.so.6`, `libm.so.6` and the loader) | verified: 32 EditMode tests (`HtnGraph.Tests.Native`) plan fixture 01, run free logic, translate errors, with this binary (and before it with the host-built one of #146); the full EditMode suite passes (1447 tests) |
| WebGL, IL2CPP | `libhtncore.a` (about 58 KB), the Emscripten 4.0.20 bundled in `WebGLSupport/BuildTools/Emscripten`, `-fno-exceptions` | build verified: IL2CPP and Emscripten link the archive (development player, 24 `htn_*` functions and both callback entry points in the `.wasm`); run verified in a browser (Chromium-based built-in browser): the proof logs `HTN native proof OK` with `matchesFixture=True freeLogicCalls=1 unmanagedCallersOnly=True` |
| Linux player, IL2CPP | same `.so` | not verified: the installed Linux module has only Mono variations |
| Linux player, Mono | same `.so` | verified inside Steam Linux Runtime sniper: the development player built by `NativeProofBuild.BuildLinux` runs headless and logs `HTN native proof OK: backend=Mono plan=go_to_key,pickup_key,go_to_door,open_door,go_to_goal matchesFixture=True freeLogicCalls=1 unmanagedCallersOnly=True` (Steam Runtime check below) |
| Android arm64-v8a, IL2CPP | `libhtncore.so` (about 255 KB), the NDK r27c (27.2.12479018) bundled in `AndroidPlayer/NDK`, clang 18, API 23, static libc++, 16 KB pages | build verified (IL2CPP, Gradle): a development APK holds `lib/arm64-v8a/libhtncore.so` and `libil2cpp.so`, every `.so` in it has 16 KB-aligned `LOAD` segments, `libil2cpp.so` imports the 24 `htn_*` functions from `htncore`, and its symbols contain the reverse P/Invoke wrappers of both callback forms; runtime on a device not run: the maintainer accepted the build as the proof, no device available (decision below) |
| Windows, macOS, iOS, consoles | `.dll`, universal `.dylib`, static `.a` | not available on this host |

**Steam Runtime check** (rule 26; Steam Linux Runtime 3.0 "sniper", depot 3.0.20261110.268881,
pressure-vessel 0.20261110.0, from `SteamLinuxRuntime_sniper/VERSIONS.txt`; Steam need not run):

- `htn_tests` built by `build_linux_release.sh --tests <folder>` runs with
  `<steamapps>/common/SteamLinuxRuntime_sniper/run -- <folder>/htn_tests`: 38 tests, 0 failed
  (the container's `/etc/os-release` reads `Steam Runtime 3 (sniper)`).
- pressure-vessel uses the host's glibc when it is newer than the runtime's (here 2.44), so that run
  checks the runtime's library stack, not the floor. The floor is checked with the runtime's own
  glibc 2.31 (`sniper_platform_<version>/files/lib/x86_64-linux-gnu/`): with a folder holding
  `libc.so.6` and `libm.so.6` links to its `libc-2.31.so` and `libm-2.31.so`,
  `<that folder>/ld-2.31.so --library-path <links folder> <folder>/htn_tests` passes the 38 tests and
  `--list` resolves the new `libhtncore.so`, while the host-built `.so` of #146 fails there with
  ``version `GLIBC_2.38' not found`` (also 2.35, 2.34, 2.32).
- Linux proof player: `Unity -batchmode -nographics -quit -projectPath unity -executeMethod
  HtnGraph.NativeProof.Editor.NativeProofBuild.BuildLinux -nativeProofOutput <folder>/NativeProof.x86_64`
  builds a development Mono player (Standalone scripting backend set to Mono and restored, as is
  the build target) with the proof scene and define; run it with
  `<steamapps>/common/SteamLinuxRuntime_sniper/run -- <folder>/NativeProof.x86_64 -batchmode -nographics -logFile <file>`
  and look in `<file>` for `HTN native proof OK: backend=Mono ...`. The runner does not quit the
  player, so stop it after the line appears. Run in #152: the player log reports
  `Linux Kernel and distribution: Linux 7.3 Steam Runtime 3 64bit`, loads the plugin from
  `NativeProof_Data/Plugins/x86_64/libhtncore.so` (byte-identical to the committed one) and logs
  `HTN native proof OK: backend=Mono plan=go_to_key,pickup_key,go_to_door,open_door,go_to_goal matchesFixture=True freeLogicCalls=1 unmanagedCallersOnly=True`.
- The player itself cannot run on the runtime's own glibc 2.31: Unity 6000.6.2f1's
  `UnityPlayer.so` and the player executable import `GLIBC_2.34` symbols (`pthread_create`,
  `sem_init`, `pthread_getspecific`, ...; `check_glibc.py --max 2.31` lists them) and need
  `libgcc_s.so.1` and `libanl.so.1`. A Unity 6000.6 Linux game therefore needs glibc 2.34 on the
  host (inside sniper, pressure-vessel supplies the host's glibc when it is newer); the plugin's
  2.28 floor is below that and never the limiting factor. The plugin alone resolves on glibc 2.31
  (`ld-2.31.so --list`, as above).

**Build steps.**

- Linux `.so` (rule 26): `native/tools/build_linux_release.sh [--output <file.so>] [--tests <folder>]`
  runs, in `quay.io/pypa/manylinux_2_28_x86_64` pinned by digest (podman when on `PATH`, else
  docker), `cmake -S native -B /tmp/build -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=gcc
  -DCMAKE_CXX_COMPILER=g++ -DHTN_WARNINGS_AS_ERRORS=ON`, builds `htncore`, strips it
  (`strip --strip-unneeded`) to the Unity plugin path (default) and runs `check_glibc.py --max 2.28`
  on it. The repository is mounted read-only and only the output folder is writable; the container
  runs as the invoking user (`--userns=keep-id` with podman, `--user <uid>:<gid>` with docker),
  without network and with `--pull=never`, so the image must have been pulled once. gcc and g++
  are named explicitly because the static libstdc++ options of rule 2 apply to gcc only.
  `--tests <folder>` also builds `htn_tests` (libstdc++ and libgcc linked statically, so it runs
  anywhere the plugin loads), checks it, runs it in the container and copies it to `<folder>`.
  `build_unity_plugins.sh` calls this script for the Linux binary. The image's default toolchain is
  gcc-toolset-14 (gcc 14.2.1) with CMake 4.5.1; its `cc`/`c++` are gcc as well. The build is
  reproducible: two runs give byte-identical files. CI (`native-tests.yml`, job `linux-release`)
  runs the same build with `htn_tests` in the same container, runs the tests and the check on both
  files, and uploads the `.so` as the artifact `libhtncore-linux-x86_64`; job
  `committed-linux-binary` checks the committed `.so` on `ubuntu-latest`.
- WebGL `.a`: with `EM_CONFIG=<editor>/Data/PlaybackEngines/WebGLSupport/BuildTools/Emscripten/.emscripten`,
  `<that folder>/emscripten/emcmake cmake -S native -B native/build-webgl -DCMAKE_BUILD_TYPE=Release
  -DHTN_BUILD_SHARED=OFF -DHTN_BUILD_TESTS=OFF -DCMAKE_CXX_FLAGS=-fno-exceptions` then
  `cmake --build native/build-webgl --target htncore_static`. The archive must come from the Emscripten
  version of the editor that links it.
- WebGL proof player: `Unity -batchmode -nographics -projectPath unity -executeMethod
  HtnGraph.NativeProof.Editor.NativeProofBuild.BuildWebGL -nativeProofOutput <folder>` builds a
  development player with compression disabled, the scene `Assets/NativeProof/NativeProof.unity`
  and the define `HTN_NATIVE_PROOF`, which compiles `Assets/NativeProof/NativeProofRunner.cs` (it
  is excluded from every other build). Serve the folder (`python3 -m http.server`), open it, and
  look in the browser console for
  `HTN native proof OK: backend=IL2CPP plan=go_to_key,pickup_key,go_to_door,open_door,go_to_goal matchesFixture=True freeLogicCalls=1 unmanagedCallersOnly=True`.
- Android `.so`: with `<ndk>` = `<editor>/Data/PlaybackEngines/AndroidPlayer/NDK`,
  `cmake -S native -B native/build-android -DCMAKE_BUILD_TYPE=Release
  -DCMAKE_TOOLCHAIN_FILE=<ndk>/build/cmake/android.toolchain.cmake -DANDROID_ABI=arm64-v8a
  -DANDROID_PLATFORM=android-23 -DANDROID_STL=c++_static -DHTN_BUILD_TESTS=OFF` then
  `cmake --build native/build-android --target htncore` and
  `<ndk>/toolchains/llvm/prebuilt/linux-x86_64/bin/llvm-strip --strip-unneeded`. The CMake file
  adds `-Wl,--exclude-libs,ALL -Wl,--gc-sections -Wl,--no-undefined -Wl,-z,max-page-size=16384`
  for Android: NDK r27 still links with 4 KB pages by default, and Android 15+ devices with 16 KB
  pages (and Google Play) require 16 KB-aligned `LOAD` segments; check with
  `llvm-readelf -lW libhtncore.so` (alignment `0x4000`). `c++_static` links libc++ into the plugin
  with its symbols hidden, so the only dependencies are `libc.so`, `libm.so` and `libdl.so`, and
  the plugin neither ships nor depends on a `libc++_shared.so` whose version could differ from the
  one Unity puts in the APK. The resulting file exports only the 24 `htn_*` functions.
  On the build host the NDK installed by Unity Hub had 35 absolute symbolic links (among them
  `clang`, `clang++`, `ld.lld`, `llvm-readelf`, `llvm-strip`) pointing into an `android-ndk-r27c`
  folder that does not exist after installation, so the NDK could not compile anything until they
  were rewritten as relative links to the same files.
- Android proof player: `Unity -batchmode -nographics -projectPath unity -executeMethod
  HtnGraph.NativeProof.Editor.NativeProofBuild.BuildAndroid -nativeProofOutput <file.apk>` builds a
  development APK with IL2CPP, ARM64 only, the application identifier
  `com.andersongacfilho.htngraph.nativeproof` (the project sets none for Android), the same scene
  and the same define, and restores every setting it changed. The callback evidence in the matrix
  came from one such build with the deprecated `EditorUserBuildSettings.androidCreateSymbols` set
  to `Debugging` (not kept in the script: its replacement, `UnityEditor.Android.UserBuildSettings`,
  only compiles where the Android module is installed). That build also writes a symbols zip and
  `<name>_BackUpThisFolder_ButDontShipItWithYourGame/il2cppOutput` beside the APK: the unstripped
  `libil2cpp.so` defines `ReversePInvokeWrapper_FreeLogicCallbacks_Check_…` and
  `NativeProofRunner_RejectAll_…` (compiled as a native entry point with `ScopedThreadAttacher`, no
  hidden `MethodInfo*`), both listed in `Il2CppReversePInvokeWrapperTable.cpp`, and every P/Invoke
  resolves `htn_*` in `"htncore"`. To check it on a device:
  `adb install -r <file.apk>`, start the app, then
  `adb logcat -s Unity | grep "HTN native proof"` must show the same `HTN native proof OK` line as
  WebGL.

**Android decision.** No Android device or emulator is available. The maintainer accepted a
successful IL2CPP ARM64 APK build as the Android proof of #146: the APK contains the plugin and
`libil2cpp.so`, the plugin is 16 KB-aligned, and the IL2CPP output contains the native entry points
of both callback forms. The proof runner has not run on a device; the `adb` commands above check it
when one is available.

### Unreal

Unreal will link `htn_core` directly through a C++ adapter module (ADR 0002), not the C ABI; that
adapter is #60 onward.
