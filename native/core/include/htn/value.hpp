// World values: Bool, Int (64-bit), Float (double) and String (an interned id), compared and
// combined with the spec's rules (C# WorldValue, #7).
#pragma once

#include <bit>
#include <cstdint>
#include <string_view>

#include "htn/api.hpp"
#include "htn/operators.hpp"
#include "htn/status.hpp"

namespace htn {

/** Kind of a world value. Values equal the C ABI's HTN_KIND_* codes and C# WorldValueKind. */
enum class ValueKind : int32_t {
    Bool = 0,
    Int = 1,
    Float = 2,
    String = 3,
};

/**
 * Id of an interned string: ids below the domain's string count are the domain's literals, the
 * others belong to one world state's overflow pool. Equal text has equal id within one state.
 */
using StringId = int32_t;

/** Name of a kind as the C# core prints it (Bool, Int, Float, String); empty outside the enum. */
HTN_CORE_API std::string_view kind_name(ValueKind kind);

/**
 * Immutable world value: one kind and one 64-bit payload (Bool 0/1, Int the value, Float its
 * bits, String its id). The default value is Bool false. Bool is never a number.
 */
class HTN_CORE_API Value {
public:
    /** Bool false. */
    constexpr Value() = default;

    /** Returns a Bool value. */
    static constexpr Value from_bool(bool b) { return Value(ValueKind::Bool, b ? 1 : 0); }

    /** Returns an Int value. */
    static constexpr Value from_int(int64_t i) { return Value(ValueKind::Int, i); }

    /** Returns a Float value. */
    static constexpr Value from_float(double f) { return Value(ValueKind::Float, std::bit_cast<int64_t>(f)); }

    /** Returns a String value holding an interned id. */
    static constexpr Value from_string(StringId id) { return Value(ValueKind::String, id); }

    /** Kind of the value. */
    constexpr ValueKind kind() const { return kind_; }

    /** True for Int and Float. */
    constexpr bool is_number() const { return kind_ == ValueKind::Int || kind_ == ValueKind::Float; }

    /** Payload of a Bool. */
    constexpr bool as_bool() const { return bits_ != 0; }

    /** Payload of an Int. */
    constexpr int64_t as_int() const { return bits_; }

    /** Payload of a Float. */
    constexpr double as_float() const { return std::bit_cast<double>(bits_); }

    /** Payload of a String: its interned id. */
    constexpr StringId as_string() const { return static_cast<StringId>(bits_); }

    /** An Int or Float as a double (Int converted, as C# does). */
    constexpr double to_double() const { return kind_ == ValueKind::Int ? static_cast<double>(bits_) : as_float(); }

    /**
     * Strict equality (C# WorldValue.Equals): same kind and same payload; Floats compare as
     * double.Equals does (NaN equals NaN, 0.0 equals -0.0). Not the `=` operator.
     */
    bool strict_equals(const Value& other) const;

    /** Hash consistent with strict_equals: both zeros hash alike, every NaN hashes alike. */
    uint64_t hash() const;

private:
    constexpr Value(ValueKind kind, int64_t bits) : kind_(kind), bits_(bits) {}

    ValueKind kind_ = ValueKind::Bool;
    int64_t bits_ = 0;
};

/** Result of ordering two numbers. */
enum class Ordering : int32_t {
    Less = -1,
    Equal = 0,
    Greater = 1,
    Unordered = 2,
};

/** Orders two numbers exactly (Int against Float without rounding); NaN is unordered. */
HTN_CORE_API Ordering order_numbers(const Value& left, const Value& right);

/**
 * Equality of the `=` operator: Bool equals only Bool, String only String with the same id,
 * numbers compare by value (Int against Float exactly).
 */
HTN_CORE_API bool values_equal(const Value& left, const Value& right);

/**
 * Evaluates `current op expected` (C# WorldValue.Compare): Ok with `out` set; Type when an
 * ordering operator gets a non-number; Argument for an operator outside the enum. Details and
 * message in `error`; the caller fills `error.key`.
 */
HTN_CORE_API Status compare_values(const Value& current, ConditionOp op, const Value& expected, bool& out,
                                   ErrorInfo& error);

/**
 * Applies `op` with `operand` to `current` (C# WorldValue.Apply): Ok with `out` set; Type,
 * DivideByZero or Overflow as the spec says; Argument for an operator outside the enum. `out` is
 * written only on Ok. Details and message in `error`; the caller fills `error.key`.
 */
HTN_CORE_API Status apply_operator(const Value& current, EffectOp op, const Value& operand, Value& out,
                                   ErrorInfo& error);

}  // namespace htn
