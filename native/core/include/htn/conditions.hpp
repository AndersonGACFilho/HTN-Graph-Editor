// Data conditions and their list builder (C# Condition and ConditionListBuilder, #9).
#pragma once

#include <cstdint>
#include <string>
#include <vector>

#include "htn/api.hpp"
#include "htn/operators.hpp"
#include "htn/status.hpp"
#include "htn/string_pool.hpp"
#include "htn/value.hpp"
#include "htn/world_state.hpp"

namespace htn {

/** Immutable test `key op expected`; a missing key fails it. Create it with make_condition. */
struct Condition {
    KeyId key = -1;
    ConditionOp op = ConditionOp::Equal;
    Value expected;
};

/**
 * Creates `key op expected` as the C# Condition constructor does (#9 rule 2): Ok; Argument for an
 * operator outside the enum (ArgumentKind::Operator, the value in ErrorInfo::op,
 * `Invalid condition operator`), a key `symbols` do not know (ArgumentKind::Key) or a String that is
 * not one of their literals (ArgumentKind::Value); Type for an ordering operator with a non-number
 * expected value (`Operator '<sym>' requires a numeric expected value for key '<key>'. Got <Kind>.`).
 */
HTN_CORE_API Status make_condition(const Symbols& symbols, KeyId key, int32_t op, const Value& expected, Condition& out,
                                   ErrorInfo& error);

/** Same key, operator and strictly equal expected value (C# Condition.Equals). */
HTN_CORE_API bool equals(const Condition& left, const Condition& right);

/** Appends the text of a value as conditions and effects print it: C# text, a String literal of `symbols` in quotes. */
HTN_CORE_API void append_literal(std::string& out, const Value& value, const Symbols& symbols);

/** Appends `Ammo > 0`, `HasA = true`, `Name = "Bob"`, `Speed <= 2.5` (C# Condition.ToString). */
HTN_CORE_API void append_text(std::string& out, const Condition& condition, const Symbols& symbols);

/**
 * Evaluates a condition (C# Condition.IsSatisfied, #9 rule 1): Ok with `satisfied` false when the key
 * is missing, otherwise `current op expected`; Type when the operator cannot compare the current
 * value, with the world value message prefixed with `Condition '<condition>': ` and the key in
 * ErrorInfo::key. Allocates nothing unless it fails.
 */
HTN_CORE_API Status evaluate(const Condition& condition, const WorldState& state, bool& satisfied, ErrorInfo& error);

/**
 * Builds a condition list, one method per operator (C# ConditionListBuilder, #9 rule 9). Each call
 * creates its condition at once; the first failure is kept (status(), error()) and every later call
 * is ignored, so the builder reports the faulty call as C# does by throwing there.
 */
class HTN_CORE_API ConditionListBuilder {
public:
    /** An empty builder over the keys and literals of `symbols`, which must outlive it. */
    explicit ConditionListBuilder(const Symbols& symbols) : symbols_(&symbols) {}

    /** Adds `key = value`. */
    ConditionListBuilder& is(KeyId key, const Value& value) { return append(key, ConditionOp::Equal, value); }

    /** Adds `key != value`. */
    ConditionListBuilder& is_not(KeyId key, const Value& value) { return append(key, ConditionOp::NotEqual, value); }

    /** Adds `key > value`. */
    ConditionListBuilder& greater(KeyId key, const Value& value) { return append(key, ConditionOp::Greater, value); }

    /** Adds `key < value`. */
    ConditionListBuilder& less(KeyId key, const Value& value) { return append(key, ConditionOp::Less, value); }

    /** Adds `key >= value`. */
    ConditionListBuilder& greater_or_equal(KeyId key, const Value& value) {
        return append(key, ConditionOp::GreaterOrEqual, value);
    }

    /** Adds `key <= value`. */
    ConditionListBuilder& less_or_equal(KeyId key, const Value& value) {
        return append(key, ConditionOp::LessOrEqual, value);
    }

    /** Adds `key op expected` (make_condition). */
    ConditionListBuilder& append(KeyId key, ConditionOp op, const Value& expected) {
        return append(key, static_cast<int32_t>(op), expected);
    }

    /** Adds `key op expected` for an operator code, which may lie outside the enum (make_condition). */
    ConditionListBuilder& append(KeyId key, int32_t op, const Value& expected);

    /** Adds an existing condition (checked as make_condition does). */
    ConditionListBuilder& add_condition(const Condition& condition) {
        return append(condition.key, static_cast<int32_t>(condition.op), condition.expected);
    }

    /** Ok, or the status of the first failed call. */
    Status status() const { return error_.code; }

    /** Details of the first failed call. */
    const ErrorInfo& error() const { return error_; }

    /** The keys and literals the builder checks against. */
    const Symbols& symbols() const { return *symbols_; }

    /** The conditions added so far, in order. */
    const std::vector<Condition>& conditions() const { return conditions_; }

    /** Snapshot of the conditions added so far; later additions do not change it. */
    std::vector<Condition> to_list() const { return conditions_; }

private:
    const Symbols* symbols_;
    std::vector<Condition> conditions_;
    ErrorInfo error_;
};

}  // namespace htn
