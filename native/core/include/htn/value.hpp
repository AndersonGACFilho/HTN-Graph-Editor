// World values: Bool, Int (64-bit) and Float (double), compared with the spec's rules.
#pragma once

#include <cstdint>

namespace htn {

/** Kind of a world value. Values equal the C ABI's HTN_KIND_* codes and C# WorldValueKind. */
enum class ValueKind : int32_t {
    Bool = 0,
    Int = 1,
    Float = 2,
};

/** Immutable world value. Bool is never a number; Int 1 and Float 1.0 compare equal by value. */
class Value {
public:
    /** False, the zero value. */
    constexpr Value() = default;

    /** Returns a Bool value. */
    static constexpr Value from_bool(bool b) { return Value(ValueKind::Bool, b ? 1 : 0, 0.0); }

    /** Returns an Int value. */
    static constexpr Value from_int(int64_t i) { return Value(ValueKind::Int, i, 0.0); }

    /** Returns a Float value. */
    static constexpr Value from_float(double f) { return Value(ValueKind::Float, 0, f); }

    /** Kind of the value. */
    constexpr ValueKind kind() const { return kind_; }

    /** True for Int and Float. */
    constexpr bool is_number() const { return kind_ == ValueKind::Int || kind_ == ValueKind::Float; }

    /** Payload of a Bool. */
    constexpr bool as_bool() const { return int_ != 0; }

    /** Payload of an Int. */
    constexpr int64_t as_int() const { return int_; }

    /** Payload of a Float. */
    constexpr double as_float() const { return float_; }

private:
    constexpr Value(ValueKind kind, int64_t i, double f) : kind_(kind), int_(i), float_(f) {}

    ValueKind kind_ = ValueKind::Bool;
    int64_t int_ = 0;
    double float_ = 0.0;
};

/** Result of ordering two numbers. */
enum class Ordering : int32_t {
    Less = -1,
    Equal = 0,
    Greater = 1,
    Unordered = 2,
};

/** Orders two numbers exactly (Int against Float without rounding); NaN is unordered. */
Ordering order_numbers(const Value& left, const Value& right);

/** Equality of the spec: Bool equals only Bool; numbers compare by value. */
bool values_equal(const Value& left, const Value& right);

}  // namespace htn
