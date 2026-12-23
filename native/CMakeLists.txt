cmake_minimum_required(VERSION 3.20)
project(htn_native VERSION 0.1.0 LANGUAGES C CXX)

option(HTN_BUILD_SHARED "Build the shared C ABI library (htncore)" ON)
option(HTN_BUILD_TESTS "Build the native tests" ON)
option(HTN_WARNINGS_AS_ERRORS "Treat compiler warnings as errors" OFF)
option(HTN_SANITIZE_THREAD "Build every target with ThreadSanitizer (gcc or clang)" OFF)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
set(CMAKE_C_STANDARD 99)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)
set(CMAKE_CXX_VISIBILITY_PRESET hidden)
set(CMAKE_VISIBILITY_INLINES_HIDDEN ON)
if(NOT CMAKE_BUILD_TYPE AND NOT CMAKE_CONFIGURATION_TYPES)
    set(CMAKE_BUILD_TYPE Release)
endif()

if(HTN_SANITIZE_THREAD)
    add_compile_options(-fsanitize=thread)
    add_link_options(-fsanitize=thread)
    if(CMAKE_CXX_COMPILER_ID STREQUAL "Clang")
        # clang links its static runtime by default, whose operator new collides with the tests'
        # counting one (tests/allocation_counter.cpp); the executable's operator new interposes the
        # shared runtime's, as with gcc, which links libtsan.so by default.
        # The runtime is libclang_rt.tsan.so in the per-target layout (recent clang) and
        # libclang_rt.tsan-x86_64.so in the older one (for example Ubuntu's clang 18);
        # -print-file-name echoes the bare name when the file is not found.
        foreach(HTN_TSAN_NAME libclang_rt.tsan.so libclang_rt.tsan-${CMAKE_SYSTEM_PROCESSOR}.so)
            execute_process(COMMAND ${CMAKE_CXX_COMPILER} -print-file-name=${HTN_TSAN_NAME}
                            OUTPUT_VARIABLE HTN_TSAN_RUNTIME OUTPUT_STRIP_TRAILING_WHITESPACE)
            if(IS_ABSOLUTE "${HTN_TSAN_RUNTIME}" AND EXISTS "${HTN_TSAN_RUNTIME}")
                break()
            endif()
        endforeach()
        if(NOT IS_ABSOLUTE "${HTN_TSAN_RUNTIME}")
            message(FATAL_ERROR "HTN_SANITIZE_THREAD: clang's shared ThreadSanitizer runtime was not found")
        endif()
        get_filename_component(HTN_TSAN_RUNTIME_DIR "${HTN_TSAN_RUNTIME}" DIRECTORY)
        add_link_options(-shared-libsan "LINKER:-rpath,${HTN_TSAN_RUNTIME_DIR}")
    endif()
endif()

# Deterministic floating point: no fast-math and no contraction into fused multiply-add anywhere;
# warnings on.
function(htn_configure_target target)
    if(MSVC)
        target_compile_options(${target} PRIVATE /W4 /fp:precise)
        if(HTN_WARNINGS_AS_ERRORS)
            target_compile_options(${target} PRIVATE /WX)
        endif()
    else()
        target_compile_options(${target} PRIVATE -Wall -Wextra -Wpedantic -Wshadow -Wconversion -Wsign-conversion
                                                 -fno-fast-math -ffp-contract=off)
        if(HTN_WARNINGS_AS_ERRORS)
            target_compile_options(${target} PRIVATE -Werror)
        endif()
    endif()
endfunction()

set(HTN_CORE_SOURCES
    core/src/agent.cpp
    core/src/builder.cpp
    core/src/conditions.cpp
    core/src/constraints.cpp
    core/src/domain.cpp
    core/src/effects.cpp
    core/src/execution.cpp
    core/src/free_logic.cpp
    core/src/operators.cpp
    core/src/planner.cpp
    core/src/planning_cost.cpp
    core/src/stable_id.cpp
    core/src/strategies.cpp
    core/src/string_pool.cpp
    core/src/text.cpp
    core/src/validation.cpp
    core/src/value.cpp
    core/src/world_state.cpp)
set(HTN_CAPI_SOURCES capi/src/htn_capi.cpp)

# Core: standard C++20, no engine types; linked directly by C++ adapters (Unreal, Godot).
add_library(htn_core STATIC ${HTN_CORE_SOURCES})
target_include_directories(htn_core PUBLIC core/include)
htn_configure_target(htn_core)

# C ABI, static, core included (one archive): for platforms that link plugins statically
# (WebGL, iOS) and for the tests.
add_library(htncore_static STATIC ${HTN_CAPI_SOURCES} ${HTN_CORE_SOURCES})
target_include_directories(htncore_static PUBLIC capi/include core/include)
target_compile_definitions(htncore_static PUBLIC HTN_STATIC)
htn_configure_target(htncore_static)
set_target_properties(htncore_static PROPERTIES OUTPUT_NAME htncore)

# C ABI, shared: libhtncore.so / htncore.dll / libhtncore.dylib.
if(HTN_BUILD_SHARED)
    add_library(htncore SHARED ${HTN_CAPI_SOURCES})
    target_include_directories(htncore PUBLIC capi/include)
    target_compile_definitions(htncore PRIVATE HTN_BUILDING)
    target_link_libraries(htncore PRIVATE htn_core)
    htn_configure_target(htncore)
    if(CMAKE_SYSTEM_NAME STREQUAL "Linux" AND NOT CMAKE_CXX_COMPILER_ID STREQUAL "Clang")
        # One self-contained file for Unity: no dependency on the host's libstdc++ version.
        target_link_options(htncore PRIVATE -static-libstdc++ -static-libgcc -Wl,--exclude-libs,ALL -Wl,--gc-sections
                                           -Wl,--no-undefined)
    elseif(ANDROID)
        # Only the htn_* symbols exported (not those of a static libc++), and 16 KB pages, which
        # Android 15+ devices require and NDK r27 does not default to.
        target_link_options(htncore PRIVATE -Wl,--exclude-libs,ALL -Wl,--gc-sections -Wl,--no-undefined
                                           -Wl,-z,max-page-size=16384)
    endif()
endif()

if(HTN_BUILD_TESTS)
    enable_testing()
    add_executable(htn_tests
        tests/test_main.cpp
        tests/allocation_counter.cpp
        tests/world_value_tests.cpp
        tests/world_value_compare_tests.cpp
        tests/world_value_apply_tests.cpp
        tests/operator_symbols_tests.cpp
        tests/world_state_tests.cpp
        tests/trial_scope_tests.cpp
        tests/string_pool_tests.cpp
        tests/text_tests.cpp
        tests/conditions_tests.cpp
        tests/condition_tests.cpp
        tests/constraint_tests.cpp
        tests/condition_list_builder_tests.cpp
        tests/constraint_evaluation_tests.cpp
        tests/constraint_library_tests.cpp
        tests/free_logic_origin_tests.cpp
        tests/free_logic_constraint_tests.cpp
        tests/unsatisfied_condition_free_logic_tests.cpp
        tests/constraint_evaluation_free_logic_tests.cpp
        tests/effect_tests.cpp
        tests/effect_set_tests.cpp
        tests/effect_list_builder_tests.cpp
        tests/effect_library_tests.cpp
        tests/free_logic_effect_set_tests.cpp
        tests/stable_id_tests.cpp
        tests/primitive_task_tests.cpp
        tests/method_tests.cpp
        tests/compound_task_tests.cpp
        tests/domain_tests.cpp
        tests/free_logic_domain_tests.cpp
        tests/domain_builder_tests.cpp
        tests/domain_builder_include_tests.cpp
        tests/method_builder_tests.cpp
        tests/primitive_builder_tests.cpp
        tests/free_logic_builder_tests.cpp
        tests/domain_validator_tests.cpp
        tests/opaque_logic_rule_tests.cpp
        tests/validation_issue_tests.cpp
        tests/validation_report_tests.cpp
        tests/planner_tests.cpp
        tests/planner_options_tests.cpp
        tests/method_decomposition_tests.cpp
        tests/planner_events_tests.cpp
        tests/planning_trace_tests.cpp
        tests/planning_cost_recorder_tests.cpp
        tests/event_tests.cpp
        tests/system_random_tests.cpp
        tests/depth_first_strategy_tests.cpp
        tests/random_strategy_tests.cpp
        tests/method_scores_tests.cpp
        tests/declared_heuristic_strategy_tests.cpp
        tests/callback_strategy_tests.cpp
        tests/executable_plan_tests.cpp
        tests/plan_validator_tests.cpp
        tests/action_registry_tests.cpp
        tests/action_execution_tests.cpp
        tests/htn_agent_tick_tests.cpp
        tests/htn_agent_stop_tests.cpp
        tests/htn_agent_control_tests.cpp
        tests/shared_fact_channel_tests.cpp
        tests/planning_queue_tests.cpp
        tests/authority_tests.cpp
        tests/two_worlds_tests.cpp
        tests/capi_tests.cpp
        tests/capi_strategy_tests.cpp
        tests/capi_planner_tests.cpp
        tests/capi_execution_tests.cpp
        tests/capi_agent_tests.cpp
        tests/c_header_check.c)
    # The event tests start threads (glibc before 2.34 needs libpthread for them).
    find_package(Threads REQUIRED)
    target_link_libraries(htn_tests PRIVATE htncore_static Threads::Threads)
    htn_configure_target(htn_tests)
    add_test(NAME htn_tests COMMAND htn_tests)
endif()
