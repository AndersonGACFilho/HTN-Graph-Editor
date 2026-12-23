// The executable plan and the two-level validation of the remaining plan (C# ExecutablePlan,
// PlanValidator, PlanValidation, PlanViolation and PlanViolationKind, #19 and #20): the planned
// primitives with their decomposition records and a cursor, the remaining records rebased on the
// cursor and flagged opened, and a validator that walks the remaining plan once on a simulated state,
// checking the methods opening at each position (opened ones by their invariants only) and then the
// primitive's preconditions.
#pragma once

#include <cstddef>
#include <cstdint>
#include <memory>
#include <span>
#include <vector>

#include "htn/api.hpp"
#include "htn/constraints.hpp"
#include "htn/domain.hpp"
#include "htn/planner.hpp"
#include "htn/status.hpp"
#include "htn/world_state.hpp"

namespace htn {

/**
 * A record of a remaining plan (C# MethodDecomposition after Rebased): its span on the remaining tasks,
 * its depth and whether execution entered it. `record` is the index of the source record in
 * ExecutablePlan::records() (its candidates), or -1 for a record given directly to the validator.
 */
struct RemainingDecomposition {
    /** Method index in the domain. */
    int32_t method = -1;
    /** Compound index in the domain. */
    int32_t compound = -1;
    int32_t start = 0;
    int32_t end = 0;
    int32_t depth = 0;
    /** Whether the method is opened (checked by its invariants only). */
    bool opened = false;
    /** Index of the source record in the executable plan, or -1. */
    int32_t record = -1;

    friend bool operator==(const RemainingDecomposition&, const RemainingDecomposition&) = default;
};

/**
 * Planned primitives with their decomposition records and an execution cursor (C# ExecutablePlan, #19).
 * An immutable value: the tasks, records and candidate pool are shared by every copy (copying adds a
 * reference and allocates nothing), and advance() and start_current() return new values. The default
 * value is the empty plan (no domain, no tasks, complete). A non-empty plan refers to its domain, which
 * must outlive it.
 */
class HTN_CORE_API ExecutablePlan {
public:
    /** The empty plan: no tasks and no records, complete, no current task. */
    ExecutablePlan() = default;

    /**
     * A plan of `domain` at cursor 0, not started: `tasks` are primitive indices, `records` decomposition
     * records whose candidates are slices of `candidates`. Argument without a message for a task, method or
     * compound index outside the domain or a candidate slice outside the pool; the record range messages
     * of MethodDecomposition::make (StartIndex, EndIndex, Depth, Failed); and, for a record ending beyond
     * the tasks, ArgumentKind::Decompositions with the C# message `Decomposition of method '<id>' spans
     * [<start>,<end>) outside a plan of <count> tasks.` (the record's position in `error.a`).
     */
    static Status make(const Domain& domain, std::vector<int32_t> tasks, std::vector<Decomposition> records,
                       std::vector<int32_t> candidates, ExecutablePlan& out, ErrorInfo& error);

    /** As make, from self-contained records (their candidates are copied into one pool, in order). */
    static Status make(const Domain& domain, std::vector<int32_t> tasks, std::span<const MethodDecomposition> records,
                       ExecutablePlan& out, ErrorInfo& error);

    /** The plan of the planner's last plan call (C# FromResult): its tasks, records and candidate pool. */
    static Status from_planner(const Planner& planner, ExecutablePlan& out, ErrorInfo& error);

    /** The domain the plan refers to; null for the empty plan. */
    const Domain* domain() const { return data_ ? data_->domain : nullptr; }

    /** Every task of the plan, executed ones included (primitive indices). */
    std::span<const int32_t> tasks() const;

    /** Records as produced by the planner, with absolute spans. */
    std::span<const Decomposition> records() const;

    /** The candidate pool the records index. */
    std::span<const int32_t> candidates() const;

    /** The candidates of a record of this plan. */
    std::span<const int32_t> candidates(const Decomposition& record) const;

    /** The failed methods of a record of this plan (a prefix of its candidates). */
    std::span<const int32_t> failed(const Decomposition& record) const;

    /** Number of tasks that already succeeded; the cursor. */
    int32_t executed_count() const { return executed_; }

    /** Whether the task at the cursor has started running. */
    bool current_started() const { return started_; }

    /** True when every task has been executed (or the plan is empty). */
    bool is_complete() const { return static_cast<std::size_t>(executed_) >= tasks().size(); }

    /** The primitive at the cursor, or -1 when the plan is complete. */
    int32_t current() const;

    /** Tasks not yet executed, starting with the current one. */
    std::span<const int32_t> remaining_tasks() const;

    /**
     * Replaces `out` with the records still relevant to the remaining tasks (#19 rule 5): those ending after
     * the cursor or empty exactly at it, rebased to [max(start - cursor, 0), end - cursor) and flagged opened
     * (rule 6), in planner order. Allocates nothing once `out` has the capacity.
     */
    void remaining_records(std::vector<RemainingDecomposition>& out) const;

    /**
     * The plan with the current task executed and the next one not started; InvalidOperation (`The plan has
     * no current task.`) when the plan is complete. The receiver is unchanged.
     */
    Status advance(ExecutablePlan& out, ErrorInfo& error) const;

    /** The plan with the current task running (the same plan when it already runs); InvalidOperation as advance. */
    Status start_current(ExecutablePlan& out, ErrorInfo& error) const;

    /**
     * Whether execution entered the span [start, end) (absolute indices): it starts before the cursor, or the
     * current task has started and the span starts at the cursor and is not empty (#19 rule 6).
     */
    bool is_opened(int32_t start, int32_t end) const;

    /** As is_opened(start, end) for a record of this plan. */
    bool is_opened(const Decomposition& record) const { return is_opened(record.start, record.end); }

    /** True when both plans share their tasks and records (copies, advanced or started ones included). */
    bool shares_data(const ExecutablePlan& other) const { return data_ == other.data_; }

private:
    struct Data {
        const Domain* domain = nullptr;
        std::vector<int32_t> tasks;
        std::vector<Decomposition> records;
        std::vector<int32_t> candidates;
    };

    std::shared_ptr<const Data> data_;
    int32_t executed_ = 0;
    bool started_ = false;
};

/** Kind of a plan violation (C# PlanViolationKind). Values equal the C ABI's HTN_VIOLATION_* codes. */
enum class PlanViolationKind : int32_t {
    /** A primitive task's preconditions no longer hold where it would execute. */
    InfeasibleTask = 0,
    /** A method's conditions no longer hold where its span is validated. */
    UnjustifiedMethod = 1,
};

/** The first point at which a remaining plan stopped being valid (C# PlanViolation, without its lists). */
struct PlanViolation {
    PlanViolationKind kind = PlanViolationKind::InfeasibleTask;
    /** Position in the remaining plan where validation stopped. */
    int32_t plan_index = 0;
    /** Compound to decompose again, or -1 when no record contains the position. */
    int32_t replan_target = -1;
    /** Method whose conditions failed (UnjustifiedMethod), else -1. */
    int32_t method = -1;
    /** Primitive that cannot execute (InfeasibleTask), else -1. */
    int32_t task = -1;
};

/**
 * The outcome of one validation (C# PlanValidation and the lists of its PlanViolation) and the buffers the
 * validator reuses: the simulated state, the remaining records, the opening order and the report. Single
 * owner; what it holds is valid until the next validation into it. Validating into a warm result allocates
 * nothing. Not copyable or movable.
 */
class HTN_CORE_API PlanValidation {
public:
    /** An empty (valid) result for states over `symbols` (a domain's). */
    explicit PlanValidation(const Symbols& symbols) : simulated_(symbols) {}

    PlanValidation(const PlanValidation&) = delete;
    PlanValidation& operator=(const PlanValidation&) = delete;

    /** True when the last validation found no violation (and before any validation). */
    bool is_valid() const { return valid_; }

    /** The violation of the last validation; meaningful only when !is_valid(). */
    const PlanViolation& violation() const { return violation_; }

    /**
     * Conditions that failed, in check order, labelled with library ids (C# FailedConditions): the
     * primitive's preconditions, or the method's preconditions then invariants (invariants only when opened).
     */
    std::span<const Unsatisfied> failed_conditions() const { return conditions_; }

    /** Distinct keys of the failed conditions in order of first appearance (C# FailedConditionKeys). */
    std::span<const KeyId> failed_condition_keys() const { return keys_; }

    /**
     * The simulated state reaching the violation (C# StateBeforeViolation): the input with the effects of the
     * earlier positions. Nothing writes it until the next validation; copy it to keep it longer.
     */
    const WorldState& state_before_violation() const { return simulated_; }

    /** The symbols of the states this result validates. */
    const Symbols& symbols() const { return simulated_.symbols(); }

private:
    friend class PlanValidator;

    void reset();

    WorldState simulated_;
    std::vector<RemainingDecomposition> records_;
    std::vector<int32_t> order_;
    std::vector<int32_t> scratch_;
    std::vector<ConstraintId> checked_;
    std::vector<Unsatisfied> conditions_;
    std::vector<KeyId> keys_;
    PlanViolation violation_;
    bool valid_ = true;
};

/**
 * Validates a remaining plan and the decomposition that produced it (C# PlanValidator, #20). Stateless:
 * one validator may serve every agent and thread; each call writes only its PlanValidation.
 */
class HTN_CORE_API PlanValidator {
public:
    /**
     * Validates `remaining_tasks` (primitive indices of `domain`) and `remaining_records` (rebased on them,
     * with opened flags) from a copy of `state`, which is never written, into `out` (#20 rules 1 to 9).
     * Returns Ok whether or not a violation was found (see out.is_valid()), or an error, `out` then holding
     * no violation: Argument without a message for a state or result of another domain or an index outside
     * the domain; the record range messages of MethodDecomposition::make for a negative start or depth or an
     * end before the start; ArgumentKind::RemainingDecompositions with the C# message `Decomposition of
     * method '<id>' spans [<start>,<end>) outside a remaining plan of <count> tasks.` (the record's position
     * in `error.a`); and condition, effect and free-logic errors, which propagate (rule 11) with the primitive
     * or method in `error.element`. `context` reaches every free-logic callback.
     */
    Status validate(const Domain& domain, std::span<const int32_t> remaining_tasks,
                    std::span<const RemainingDecomposition> remaining_records, const WorldState& state, void* context,
                    PlanValidation& out, ErrorInfo& error) const;

    /**
     * Validates the remaining tasks and records of `plan` (C# Validate(plan, state)); the empty plan is
     * valid. Errors as above.
     */
    Status validate(const ExecutablePlan& plan, const WorldState& state, void* context, PlanValidation& out,
                    ErrorInfo& error) const;
};

}  // namespace htn
