// Depth-first planner with method-level backtracking over one copy of the state.
#pragma once

#include <cstddef>
#include <cstdint>
#include <span>
#include <vector>

#include "htn/api.hpp"
#include "htn/domain.hpp"
#include "htn/status.hpp"
#include "htn/world_state.hpp"

namespace htn {

/** A method that succeeded: its primitives are plan[start, end). */
struct Decomposition {
    /** Method index in the domain. */
    int32_t method = -1;
    /** Compound index in the domain. */
    int32_t compound = -1;
    int32_t start = 0;
    int32_t end = 0;
    int32_t depth = 0;
};

/**
 * Plans root tasks against a frozen domain. Single owner: one plan call at a time; its
 * buffers are reused, so planning does not allocate after warm-up.
 */
class HTN_CORE_API Planner {
public:
    /** Smallest and largest depth limit. */
    static constexpr int32_t kMinDepth = 1;
    static constexpr int32_t kMaxDepth = 1024;

    /** Default depth limit. */
    static constexpr int32_t kDefaultDepth = 64;

    /** Binds the planner to `domain`, which must outlive it, and a depth limit in [1, 1024]. */
    Planner(const Domain& domain, int32_t max_depth);

    /**
     * Plans `roots` in order from a copy of `state` (a state of the planner's domain, else
     * Argument), which is never written. A method is feasible when its preconditions and then its
     * invariants hold. Returns Ok when every root planned, NoPlan when a root failed (the result
     * holds the prefix), or an error (details in last_error()). `context` is passed to every
     * free-logic constraint and effect set.
     */
    Status plan(const WorldState& state, std::span<const TaskRef> roots, void* context = nullptr);

    /** Primitive indices of the last plan call. */
    const std::vector<int32_t>& tasks() const { return tasks_; }

    /** Decomposition records of the last plan call, inner methods first. */
    const std::vector<Decomposition>& records() const { return records_; }

    /** Number of roots the last plan call planned. */
    int32_t planned_roots() const { return planned_roots_; }

    /** Details of the last failed plan call. */
    const ErrorInfo& last_error() const { return error_; }

    /** Depth limit. */
    int32_t max_depth() const { return max_depth_; }

    /** True during a plan call (a nested call is Reentrant). */
    bool is_planning() const { return planning_; }

    /** A buffer for adapters that convert roots before plan(); reused, so converting does not allocate after warm-up.
     */
    std::vector<TaskRef>& root_buffer() { return root_buffer_; }

private:
    enum class Outcome { Planned, Failed, Error };

    Outcome plan_task(TaskRef task, int32_t depth);
    Outcome plan_primitive(int32_t primitive);
    Outcome plan_compound(int32_t compound, int32_t depth);

    const Domain& domain_;
    int32_t max_depth_;
    WorldState work_;
    std::vector<int32_t> tasks_;
    std::vector<Decomposition> records_;
    std::vector<int32_t> feasible_;
    std::vector<TaskRef> root_buffer_;
    ErrorInfo error_;
    void* context_ = nullptr;
    int32_t planned_roots_ = 0;
    bool planning_ = false;
};

}  // namespace htn
