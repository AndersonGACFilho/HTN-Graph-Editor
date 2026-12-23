// The planner (C# Planner, PlannerOptions, MethodDecomposition, PlanningStats, PlanningTraceEntry, #16
// and #18): depth-first decomposition with method-level backtracking over one copy of the state, a
// method selection strategy per planner, decomposition records with their candidates and failed
// methods, and the planner's events (plan built, plan decided, trace), whose payloads are views built
// only when the event has subscribers.
#pragma once

#include <cstddef>
#include <cstdint>
#include <span>
#include <vector>

#include "htn/api.hpp"
#include "htn/constraints.hpp"
#include "htn/domain.hpp"
#include "htn/events.hpp"
#include "htn/status.hpp"
#include "htn/strategies.hpp"
#include "htn/world_state.hpp"

namespace htn {

/** Limits that keep one plan call bounded (C# PlannerOptions). */
struct HTN_CORE_API PlannerOptions {
    /** Default number of nested compound levels a plan may expand. */
    static constexpr int32_t kDefaultMaxDepth = 64;
    /** Largest accepted depth limit. */
    static constexpr int32_t kMaxSupportedDepth = 1024;

    /** A compound is expanded only when its depth is lower than this value. */
    int32_t max_depth = kDefaultMaxDepth;

    /**
     * Options with `max_depth`, or Argument (ArgumentKind::MaxDepth, the value in `error.a`) with the C#
     * message `MaxDepth must lie in [1, 1024], got <value>.`
     */
    static Status make(int32_t max_depth, PlannerOptions& out, ErrorInfo& error);
};

/**
 * A method kept in a plan: its primitives are plan[start, end). Its candidates (the order the strategy
 * returned) and failed methods (a prefix of the candidates: the methods tried before it) are
 * candidates[candidates_start, candidates_start + candidate_count) of the planner's candidate pool
 * (Planner::candidates, PlanDecision::candidates), so recording allocates nothing after warm-up.
 */
struct Decomposition {
    /** Method index in the domain. */
    int32_t method = -1;
    /** Compound index in the domain. */
    int32_t compound = -1;
    int32_t start = 0;
    int32_t end = 0;
    int32_t depth = 0;
    /** First candidate in the pool. */
    int32_t candidates_start = 0;
    /** Number of candidates. */
    int32_t candidate_count = 0;
    /** Number of failed methods: the first failed_count candidates. */
    int32_t failed_count = 0;
};

/**
 * Checks the ranges of a record as MethodDecomposition::make does (C# MethodDecomposition's constructor):
 * Ok, or Argument with `The start index must not be negative.` (ArgumentKind::StartIndex), `The end index
 * must not be below the start index.` (EndIndex), `The depth must not be negative.` (Depth) or `The failed
 * count must lie in [0, <candidates>], got <value>.` (Failed); the value in `error.a`.
 */
HTN_CORE_API Status check_decomposition(int32_t start, int32_t end, int32_t depth, std::size_t candidates,
                                        int32_t failed_count, ErrorInfo& error);

/**
 * A self-contained decomposition record (C# MethodDecomposition): method, compound, half-open span,
 * depth, candidates, failed methods (a prefix of the candidates) and the opened flag the executable
 * plan sets. Immutable value.
 */
class HTN_CORE_API MethodDecomposition {
public:
    /** An empty record (method and compound -1); assign one made by make() to it. */
    MethodDecomposition() = default;

    /**
     * A record, or Argument with the C# messages: `The start index must not be negative.`
     * (ArgumentKind::StartIndex), `The end index must not be below the start index.` (EndIndex), `The depth
     * must not be negative.` (Depth), and `The failed count must lie in [0, <candidates>], got <value>.`
     * (Failed); the value in `error.a`.
     */
    static Status make(int32_t method, int32_t compound, int32_t start, int32_t end, int32_t depth,
                       std::vector<int32_t> candidates, int32_t failed_count, bool opened, MethodDecomposition& out,
                       ErrorInfo& error);

    int32_t method() const { return method_; }
    int32_t compound() const { return compound_; }
    int32_t start() const { return start_; }
    int32_t end() const { return end_; }
    int32_t depth() const { return depth_; }

    /** Feasible methods in the order the strategy offered them. */
    std::span<const int32_t> candidates() const { return candidates_; }

    /** Methods tried before method() and discarded by backtracking (a prefix of candidates()). */
    std::span<const int32_t> failed() const {
        return std::span<const int32_t>(candidates_).first(static_cast<std::size_t>(failed_count_));
    }

    /** Whether execution entered the span; false in planner output. */
    bool opened() const { return opened_; }

    /** True when the span holds no primitive. */
    bool is_empty() const { return start_ == end_; }

    /** A copy with a new span and opened flag, checked as make() checks. */
    Status rebased(int32_t start, int32_t end, bool opened, MethodDecomposition& out, ErrorInfo& error) const;

    /** Same method, compound, span, depth, flag, and candidate and failed sequences. */
    friend bool operator==(const MethodDecomposition&, const MethodDecomposition&) = default;

private:
    int32_t method_ = -1;
    int32_t compound_ = -1;
    int32_t start_ = 0;
    int32_t end_ = 0;
    int32_t depth_ = 0;
    std::vector<int32_t> candidates_;
    int32_t failed_count_ = 0;
    bool opened_ = false;
};

/** Kind of a trace entry (C# PlanningTraceKind). Values equal the C ABI's HTN_TRACE_* codes. */
enum class PlanningTraceKind : int32_t {
    /** A root is about to be planned. */
    RootStarted = 0,
    /** A compound was expanded and the strategy returned its order. */
    CompoundExpanded = 1,
    /** A method's decomposition succeeded. */
    MethodApplied = 2,
    /** A method's decomposition failed and was rolled back. */
    MethodFailed = 3,
    /** A primitive was added to the plan. */
    PrimitivePlanned = 4,
    /** A primitive's preconditions failed. */
    PrimitiveRejected = 5,
    /** A compound was not expanded because of the depth limit. */
    DepthLimitReached = 6,
    /** The first root that could not be planned. */
    RootUnplanned = 7,
};

/** A method filtered out (C# InfeasibleMethod): its failed conditions are conditions[start, start + count) of the
 * entry. */
struct InfeasibleMethod {
    int32_t method = -1;
    int32_t conditions_start = 0;
    int32_t condition_count = 0;
};

/**
 * One step of the search (C# PlanningTraceEntry), a view valid only while the handler runs: the spans
 * point into the planner's buffers. Fields that do not apply to the kind are -1 or empty.
 */
struct PlanningTraceEntry {
    PlanningTraceKind kind = PlanningTraceKind::RootStarted;
    /** Root, compound or primitive concerned (index -1 for a root of an unknown type). */
    TaskRef task;
    int32_t depth = 0;
    /** Method applied or failed (MethodApplied, MethodFailed). */
    int32_t method = -1;
    /** Plan index of a planned primitive or start of an applied method. */
    int32_t start = -1;
    /** End of an applied method's span. */
    int32_t end = -1;
    /** Feasible methods in port order (CompoundExpanded). */
    std::span<const int32_t> feasible;
    /** Order the strategy returned (CompoundExpanded). */
    std::span<const int32_t> offered;
    /** Methods filtered out, in port order (CompoundExpanded). */
    std::span<const InfeasibleMethod> infeasible;
    /**
     * Failed conditions: of the rejected primitive (PrimitiveRejected), or of every infeasible method back
     * to back, preconditions then invariants (CompoundExpanded). Entries are labelled with library ids.
     */
    std::span<const Unsatisfied> conditions;
    /** The simulated state, read-only (String actuals are its ids). */
    const WorldState* state = nullptr;
};

/** Cost of one plan call (C# PlanningStats), a view valid only while the handler runs. */
struct PlanningStats {
    /** Wall-clock time from the start of the call to just before the event, in 100 ns ticks (C# TimeSpan ticks). */
    int64_t duration_ticks = 0;
    /** Feasible methods of every expansion, abandoned branches included, in expansion order. */
    std::span<const int32_t> feasible_methods;
    /** Methods attempted, in attempt order. */
    std::span<const int32_t> tried_methods;
    /** Attempts whose decomposition failed. */
    int32_t backtracks = 0;
    /** Deepest compound expanded; 0 when only roots or nothing were expanded. */
    int32_t max_depth = 0;
};

/** The records of a returned plan (C# PlanDecided's list), a view valid only while the handler runs. */
struct PlanDecision {
    /** Records of the planned prefix, children before their parent. */
    std::span<const Decomposition> records;
    /** The candidate pool the records index. */
    std::span<const int32_t> candidates;

    /** The candidates of a record of this decision. */
    std::span<const int32_t> candidates_of(const Decomposition& record) const {
        return candidates.subspan(static_cast<std::size_t>(record.candidates_start),
                                  static_cast<std::size_t>(record.candidate_count));
    }

    /** The failed methods of a record of this decision. */
    std::span<const int32_t> failed_of(const Decomposition& record) const {
        return candidates_of(record).first(static_cast<std::size_t>(record.failed_count));
    }
};

/**
 * Plans root tasks against a frozen domain with a method selection strategy. Single owner, one plan
 * call at a time (a nested call is Reentrant); different planners may plan concurrently over one
 * domain. Its buffers are reused, so planning a data-only domain does not allocate after warm-up when
 * no event has subscribers (and a handler that allocates nothing keeps it so). Not copyable or movable.
 */
class HTN_CORE_API Planner {
public:
    /** Smallest and largest depth limit. */
    static constexpr int32_t kMinDepth = 1;
    static constexpr int32_t kMaxDepth = PlannerOptions::kMaxSupportedDepth;

    /** Default depth limit. */
    static constexpr int32_t kDefaultDepth = PlannerOptions::kDefaultMaxDepth;

    /** A depth-first planner of `domain`, which must outlive it, with a depth limit in [1, 1024]. */
    Planner(const Domain& domain, int32_t max_depth);

    /**
     * A planner of `domain` ordering methods with `strategy` (depth-first when null), which must outlive
     * it and serves one plan call at a time (a stateful strategy belongs to one planner).
     */
    Planner(const Domain& domain, MethodSelectionStrategy* strategy, PlannerOptions options = PlannerOptions());

    Planner(const Planner&) = delete;
    Planner& operator=(const Planner&) = delete;

    /**
     * Plans `roots` in order from a copy of `state` (a state of the planner's domain, else Argument),
     * which is never written. Returns Ok when every root planned, NoPlan when a root failed (the result
     * holds the prefix), or an error, details in last_error(): a condition, effect, free logic, strategy
     * or ordering failure (MethodOrdering), a root of an unknown type (a TaskRef with index -1,
     * UnknownTaskType when reached; planned_roots() is its position), a handler that aborted the call
     * (Callback), a root index outside the domain (Argument, before anything runs) or Reentrant. After an
     * error the tasks, records and candidates are empty and neither plan_built nor plan_decided is
     * raised. `context` is passed to every free-logic, score, strategy and event callback.
     */
    Status plan(const WorldState& state, std::span<const TaskRef> roots, void* context = nullptr);

    /** Primitive indices of the last plan call. */
    const std::vector<int32_t>& tasks() const { return tasks_; }

    /** Decomposition records of the last plan call, inner methods first. */
    const std::vector<Decomposition>& records() const { return records_; }

    /** The candidate pool the records index. */
    const std::vector<int32_t>& candidates() const { return candidates_; }

    /** The candidates of a record of the last plan call. */
    std::span<const int32_t> candidates(const Decomposition& record) const {
        return PlanDecision{records_, candidates_}.candidates_of(record);
    }

    /** The failed methods of a record of the last plan call. */
    std::span<const int32_t> failed(const Decomposition& record) const {
        return PlanDecision{records_, candidates_}.failed_of(record);
    }

    /** Number of roots the last plan call planned (after an error, the position of the root it failed in). */
    int32_t planned_roots() const { return planned_roots_; }

    /** The simulated state after the last plan call (valid until the next one). */
    const WorldState& simulated() const { return work_; }

    /** Details of the last failed plan call. */
    const ErrorInfo& last_error() const { return error_; }

    /** The domain the planner plans in. */
    const Domain& domain() const { return domain_; }

    /** Depth limit. */
    int32_t max_depth() const { return options_.max_depth; }

    /** Options. */
    const PlannerOptions& options() const { return options_; }

    /** The strategy that orders methods. */
    MethodSelectionStrategy& strategy() const { return *strategy_; }

    /** True during a plan call (a nested call is Reentrant). */
    bool is_planning() const { return planning_; }

    /** The context of the plan call in progress, or null. */
    void* context() const { return context_; }

    /** A buffer for adapters that convert roots before plan(); reused, so converting does not allocate after warm-up.
     */
    std::vector<TaskRef>& root_buffer() { return root_buffer_; }

    /** Raised once per plan call that returns Ok or NoPlan, after the search, with its cost (C# PlanBuilt). */
    Event<PlanningStats>& plan_built() { return plan_built_; }

    /** Raised once per plan call that returns Ok or NoPlan, after plan_built, with the returned records (C#
     * PlanDecided). */
    Event<PlanDecision>& plan_decided() { return plan_decided_; }

    /** Raised synchronously for each step of the search (C# TraceRecorded). */
    Event<PlanningTraceEntry>& trace_recorded() { return trace_recorded_; }

    /**
     * Called by a handler during a plan call (the counterpart of a C# handler that throws): the call stops
     * at the end of the current invocation and fails with Callback, `code` in last_error().a. Ignored
     * outside a plan call and after the first abort.
     */
    void abort_plan(int32_t code);

private:
    enum class Outcome { Planned, Failed, Error };

    Outcome plan_task(TaskRef task, int32_t depth);
    Outcome plan_primitive(int32_t primitive, int32_t depth);
    Outcome plan_compound(int32_t compound, int32_t depth);
    Outcome try_methods(int32_t compound, int32_t depth, std::size_t ordered_frame, std::size_t count);
    Outcome order(int32_t compound, int32_t depth, std::size_t feasible_frame, std::size_t ordered_frame,
                  std::size_t count);
    Outcome trace_expanded(int32_t compound, int32_t depth, std::size_t feasible_frame, std::size_t ordered_frame,
                           std::size_t count);
    Outcome trace_rejected(int32_t primitive, int32_t depth);
    Outcome trace(PlanningTraceKind kind, TaskRef task, int32_t depth, int32_t method = -1, int32_t start = -1,
                  int32_t end = -1);
    Outcome emit(const PlanningTraceEntry& entry);
    bool aborted();
    Outcome fail(const ErrorInfo& error, int32_t element, ElementKind kind);

    const Domain& domain_;
    DepthFirstStrategy depth_first_;
    MethodSelectionStrategy* strategy_;
    PlannerOptions options_;
    WorldState work_;
    std::vector<int32_t> tasks_;
    std::vector<Decomposition> records_;
    std::vector<int32_t> candidates_;
    std::vector<int32_t> feasible_;
    std::vector<int32_t> ordered_;
    std::vector<uint8_t> used_;
    std::vector<int32_t> feasible_ids_;
    std::vector<int32_t> tried_ids_;
    std::vector<InfeasibleMethod> infeasible_;
    std::vector<Unsatisfied> conditions_;
    std::vector<TaskRef> root_buffer_;
    Event<PlanningStats> plan_built_;
    Event<PlanDecision> plan_decided_;
    Event<PlanningTraceEntry> trace_recorded_;
    ErrorInfo error_;
    void* context_ = nullptr;
    int32_t planned_roots_ = 0;
    int32_t backtracks_ = 0;
    int32_t deepest_ = 0;
    int32_t abort_code_ = 0;
    bool planning_ = false;
    bool stats_on_ = false;
    bool trace_on_ = false;
    bool aborted_ = false;
};

}  // namespace htn
