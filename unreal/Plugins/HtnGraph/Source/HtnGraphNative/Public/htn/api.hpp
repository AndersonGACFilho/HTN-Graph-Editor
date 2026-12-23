// Export annotation of the core's C++ API. Empty by default: the CMake builds link the core
// statically (htn_core, htncore_static) or export only the C ABI's htn_* functions (htncore). An
// engine that compiles the core as a shared library of its own (Unreal's HtnGraphNative module in
// modular builds) defines HTN_CORE_BUILD_SHARED where it compiles the core and HTN_CORE_USE_SHARED
// where it links it, or defines HTN_CORE_API itself.
#pragma once

#if defined(HTN_CORE_API)
// Defined by the build.
#elif defined(HTN_CORE_BUILD_SHARED)
#if defined(_WIN32)
#define HTN_CORE_API __declspec(dllexport)
#else
#define HTN_CORE_API __attribute__((visibility("default")))
#endif
#elif defined(HTN_CORE_USE_SHARED)
#if defined(_WIN32)
#define HTN_CORE_API __declspec(dllimport)
#else
#define HTN_CORE_API __attribute__((visibility("default")))
#endif
#else
#define HTN_CORE_API
#endif
