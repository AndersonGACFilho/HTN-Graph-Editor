#include "htn/value.hpp"

#include <cmath>

namespace htn {
namespace {

constexpr double kTwoToThe63 = 9223372036854775808.0;

// Exact ordering of an int64 against a double, without converting the int64 to double.
Ordering order_int_float(int64_t a, double b) {
    if (std::isnan(b)) {
        return Ordering::Unordered;
    }
    if (b >= kTwoToThe63) {
        return Ordering::Less;
    }
    if (b < -kTwoToThe63) {
        return Ordering::Greater;
    }
    const double floor = std::floor(b);
    const auto floor_as_int = static_cast<int64_t>(floor);
    if (a < floor_as_int) {
        return Ordering::Less;
    }
    if (a > floor_as_int) {
        return Ordering::Greater;
    }
    return b > floor ? Ordering::Less : Ordering::Equal;
}

Ordering reverse(Ordering o) {
    switch (o) {
        case Ordering::Less: return Ordering::Greater;
        case Ordering::Greater: return Ordering::Less;
        default: return o;
    }
}

}  // namespace

Ordering order_numbers(const Value& left, const Value& right) {
    if (left.kind() == ValueKind::Int) {
        if (right.kind() == ValueKind::Int) {
            const int64_t a = left.as_int();
            const int64_t b = right.as_int();
            return a < b ? Ordering::Less : (a > b ? Ordering::Greater : Ordering::Equal);
        }
        return order_int_float(left.as_int(), right.as_float());
    }
    if (right.kind() == ValueKind::Int) {
        return reverse(order_int_float(right.as_int(), left.as_float()));
    }
    const double a = left.as_float();
    const double b = right.as_float();
    if (a < b) {
        return Ordering::Less;
    }
    if (a > b) {
        return Ordering::Greater;
    }
    return a == b ? Ordering::Equal : Ordering::Unordered;
}

bool values_equal(const Value& left, const Value& right) {
    if (left.kind() == ValueKind::Bool || right.kind() == ValueKind::Bool) {
        return left.kind() == right.kind() && left.as_bool() == right.as_bool();
    }
    return order_numbers(left, right) == Ordering::Equal;
}

}  // namespace htn
