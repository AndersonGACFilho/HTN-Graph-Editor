// Named constraints (data or free logic), their library, list evaluation and the report of what
// failed (C# Constraint, ConstraintLibrary, ConstraintEvaluation and UnsatisfiedCondition, #9 and
// #59).
#pragma once

#include <cstdint>
#include <memory>
#include <span>
#include <string>
#include <string_view>
#include <unordered_map>
#include <vector>

#include "htn/api.hpp"
#include "htn/conditions.hpp"
#include "htn/free_logic.hpp"
#include "htn/status.hpp"
#include "htn/value.hpp"
#include "htn/world_state.hpp"

namespace htn {

/** Dense id of a constraint in a library. */
using ConstraintId = int32_t;

/**
 * Free logic of an opaque constraint, written by the engine user. check() returns 1 when the
 * constraint holds, 0 when it does not, and a negative code to abort (reported as Status::Callback
 * with the code in ErrorInfo::a). It must only read the state. `context` is the pointer the caller
 * passed to the evaluation or plan call. Shared read-only by every user of the domain.
 */
class ConstraintLogic {
public:
    virtual ~ConstraintLogic() = default;

    /** Evaluates the constraint against `state`. */
    virtual int32_t check(const WorldState& state, void* context) const = 0;

    /** True when `other` is the same logic (C#: the same delegate, or equal class instances). */
    virtual bool equals(const ConstraintLogic& other) const = 0;
};

/** One report entry: a condition that failed, or a free-logic constraint that did not hold. */
struct Unsatisfied {
    /** The constraint, as the caller identified it. */
    ConstraintId constraint = -1;
    /** Index of the failed condition in the constraint; -1 for free logic. */
    int32_t condition = -1;
    /** Whether the key was present; `actual` is its value then. */
    bool has_actual = false;
    Value actual;

    /** True for a free-logic constraint (no condition, no key). */
    bool is_opaque() const { return condition < 0; }

    /** True when the condition failed because its key was missing. */
    bool is_key_missing() const { return !is_opaque() && !has_actual; }
};

/**
 * Immutable named group of conditions that must all hold, or a named piece of free logic. Copies
 * share the free logic.
 */
class HTN_CORE_API Constraint {
public:
    /** An unnamed data constraint with no condition; assign a constraint made by make*() to it. */
    Constraint() = default;

    /**
     * A data constraint (C# `new Constraint(name, conditions)`): the name is trimmed
     * (trim_whitespace); a blank name is Argument (ArgumentKind::Name,
     * `Constraint name must not be empty`).
     */
    static Status make(std::string_view name, std::span<const Condition> conditions, Constraint& out, ErrorInfo& error);

    /**
     * A data constraint from a builder (C# Constraint.Named): the builder's first failure, if any,
     * then the checks of make().
     */
    static Status make(std::string_view name, const ConditionListBuilder& builder, Constraint& out, ErrorInfo& error);

    /**
     * A free-logic constraint (C# Constraint.Custom for a lambda, Constraint.FromClass for a class):
     * `origin` is the source file of a lambda or the full type name of a class. Checks in the C#
     * order: a blank name (lambda: ArgumentKind::Name, `Constraint name must not be empty`; class:
     * ArgumentKind::Logic, `Constraint class '<type>' has an empty Name`), a null `logic` (Argument),
     * then a negative line of a lambda (FreeLogicOrigin::for_lambda).
     */
    static Status make_opaque(std::string_view name, std::shared_ptr<const ConstraintLogic> logic, FreeLogicKind kind,
                              std::string_view origin, int32_t source_line, Constraint& out, ErrorInfo& error);

    /** Name, trimmed. */
    const std::string& name() const { return name_; }

    /** Conditions in declaration order; empty for free logic. */
    std::span<const Condition> conditions() const { return conditions_; }

    /** True for free logic, whose conditions are not visible as data. */
    bool is_opaque() const { return logic_ != nullptr; }

    /** Where the free logic lives; meaningful only when is_opaque(). */
    const FreeLogicOrigin& origin() const { return origin_; }

    /** The free logic; nullptr for a data constraint. */
    const ConstraintLogic* logic() const { return logic_.get(); }

    /**
     * Whether every condition holds, stopping at the first that does not (#9 rule 6); for free
     * logic, the logic's answer (#59 rule 4): the state's version is read before and after the call,
     * and a change is InvalidOperation (`Free-logic constraint '<name>' (<origin>) changed the world
     * state; constraints must only read it.`); a negative answer is Callback (code in ErrorInfo::a).
     * Allocates nothing unless it fails.
     */
    Status is_satisfied(const WorldState& state, void* context, bool& satisfied, ErrorInfo& error) const;

    /**
     * Appends every condition that does not hold, without short-circuit (#9 rule 7), labelled with
     * `id`; a failing free-logic constraint appends one opaque entry (#59 rule 7).
     */
    Status find_unsatisfied(ConstraintId id, const WorldState& state, void* context, std::vector<Unsatisfied>& out,
                            ErrorInfo& error) const;

    /**
     * Same name and equal conditions in the same order; for free logic, same name, origin and equal
     * logic. Free logic never equals data (#59 rule 13).
     */
    bool equals(const Constraint& other) const;

    /**
     * A copy named `name` (trimmed, not blank) with the same conditions or the same free logic and
     * origin (C# WithName, used by Include); a data constraint takes `conditions` instead of its own
     * (the same conditions over other symbols).
     */
    Constraint with_name(std::string_view name, std::vector<Condition> conditions) const;

private:
    Status check_logic(const WorldState& state, void* context, bool& satisfied, ErrorInfo& error) const;

    std::string name_;
    std::vector<Condition> conditions_;
    std::shared_ptr<const ConstraintLogic> logic_;
    FreeLogicOrigin origin_;
};

/**
 * Appends the text of a report entry (C# UnsatisfiedCondition.ToString):
 * `Has Ammo: Ammo > 0 (actual 0)`, `Has Ammo: Ammo > 0 (missing)` or
 * `Has A or B: free logic not satisfied (lambda at Domain.cs:42)`. `state` is the state the report
 * was made on (it holds the strings of actual values).
 */
HTN_CORE_API void append_text(std::string& out, const Unsatisfied& entry, const Constraint& constraint,
                              const WorldState& state);

/**
 * Constraints addressable by name (C# ConstraintLibrary, #9 rule 14): names compare byte for byte
 * (ordinal), the order of addition is kept, and a repeated name is rejected even when the
 * constraints are equal. Ids are 0 to size() - 1 in order of addition.
 */
class HTN_CORE_API ConstraintLibrary {
public:
    /**
     * Adds a constraint: Ok, or Argument (ArgumentKind::Library, GroupKind::Constraint with group -1,
     * `Duplicate constraint name '<name>'`).
     */
    Status add(Constraint constraint, ConstraintId& out, ErrorInfo& error);

    /** Number of constraints. */
    int32_t size() const { return static_cast<int32_t>(constraints_.size()); }

    /** True when `id` names a constraint of the library. */
    bool contains(ConstraintId id) const { return id >= 0 && id < size(); }

    /** The constraint of a valid id. */
    const Constraint& at(ConstraintId id) const { return constraints_[static_cast<std::size_t>(id)]; }

    /** The id of the constraint named `name`, or -1. */
    ConstraintId find(std::string_view name) const;

    /** The id of the constraint named `name`: Ok, or NotFound (`No constraint named '<name>'`). */
    Status get(std::string_view name, ConstraintId& out, ErrorInfo& error) const;

private:
    std::vector<Constraint> constraints_;
    std::unordered_map<std::string, ConstraintId> by_name_;
};

/**
 * Whether every constraint of `ids` holds (C# ConstraintEvaluation.AreSatisfied, #9 rule 10): in
 * order, stopping at the first failure; true for an empty list. An id the library does not hold is
 * Argument when reached. A failure names the constraint in ErrorInfo::group. Allocates nothing
 * unless it fails.
 */
HTN_CORE_API Status are_satisfied(const ConstraintLibrary& library, std::span<const ConstraintId> ids,
                                  const WorldState& state, void* context, bool& satisfied, ErrorInfo& error);

/**
 * Replaces `out` with every failing condition, constraints and conditions in declaration order
 * (C# ConstraintEvaluation.FindUnsatisfied, #9 rule 11), entries labelled with their constraint id.
 */
HTN_CORE_API Status find_unsatisfied(const ConstraintLibrary& library, std::span<const ConstraintId> ids,
                                     const WorldState& state, void* context, std::vector<Unsatisfied>& out,
                                     ErrorInfo& error);

/**
 * As find_unsatisfied, appending to `out` instead of replacing it (the planner's trace lists the failed
 * preconditions and then the failed invariants of a method in one buffer).
 */
HTN_CORE_API Status append_unsatisfied(const ConstraintLibrary& library, std::span<const ConstraintId> ids,
                                       const WorldState& state, void* context, std::vector<Unsatisfied>& out,
                                       ErrorInfo& error);

/**
 * Replaces `out` with the keys of the failing conditions, distinct, in order of first appearance
 * (C# ConstraintEvaluation.FindUnsatisfiedKeys, #9 rule 12); free logic adds no key (#59 rule 8).
 */
HTN_CORE_API Status find_unsatisfied_keys(const ConstraintLibrary& library, std::span<const ConstraintId> ids,
                                          const WorldState& state, void* context, std::vector<KeyId>& out,
                                          ErrorInfo& error);

}  // namespace htn
