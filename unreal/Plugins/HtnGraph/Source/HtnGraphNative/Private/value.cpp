#include "htn/value.hpp"

#include <array>
#include <cmath>
#include <cstddef>
#include <limits>
#include <string>

#include "htn/text.hpp"

namespace htn {
namespace {

constexpr double kTwoToThe63 = 9223372036854775808.0;
constexpr int64_t kMaxInt = std::numeric_limits<int64_t>::max();
constexpr int64_t kMinInt = std::numeric_limits<int64_t>::min();
constexpr uint64_t kNaNHash = 0x7FF8000000000000ULL;
constexpr uint64_t kKindHashFactor = 397;

constexpr std::array<std::string_view, 4> kKindNames = {"Bool", "Int", "Float", "String"};

// Exact ordering of an int64 against a double, without converting the int64 to double (rule 8).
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

// Resets `error` to a failure of `code` about operator `op` of `op_kind`.
Status fail(ErrorInfo& error, Status code, OperatorKind op_kind, int32_t op) {
    error = ErrorInfo{};
    error.code = code;
    error.op = op;
    error.op_kind = op_kind;
    return code;
}

// "Operator '<sym>' requires numeric values. Got <A> and <B>."
Status numeric_error(ErrorInfo& error, OperatorKind op_kind, int32_t op, std::string_view symbol, const Value& left,
                     const Value& right) {
    fail(error, Status::Type, op_kind, op);
    error.left_kind = static_cast<int32_t>(left.kind());
    error.right_kind = static_cast<int32_t>(right.kind());
    error.message.append("Operator '").append(symbol).append("' requires numeric values. Got ");
    error.message.append(kind_name(left.kind())).append(" and ").append(kind_name(right.kind())).append(".");
    return Status::Type;
}

Status divide_by_zero(ErrorInfo& error, EffectOp op, std::string_view message) {
    fail(error, Status::DivideByZero, OperatorKind::Effect, static_cast<int32_t>(op));
    error.message.assign(message);
    return Status::DivideByZero;
}

// "Operator '<sym>' overflows a 64-bit integer: <a> <sym> <b>."
Status int_overflow(ErrorInfo& error, EffectOp op, int64_t a, int64_t b) {
    fail(error, Status::Overflow, OperatorKind::Effect, static_cast<int32_t>(op));
    error.a = a;
    error.b = b;
    const std::string_view symbol = to_symbol(op);
    error.message.append("Operator '").append(symbol).append("' overflows a 64-bit integer: ");
    append_int(error.message, a);
    error.message.append(" ").append(symbol).append(" ");
    append_int(error.message, b);
    error.message.append(".");
    return Status::Overflow;
}

bool checked_add(int64_t a, int64_t b, int64_t& out) {
    if ((b > 0 && a > kMaxInt - b) || (b < 0 && a < kMinInt - b)) {
        return false;
    }
    out = a + b;
    return true;
}

bool checked_subtract(int64_t a, int64_t b, int64_t& out) {
    if ((b < 0 && a > kMaxInt + b) || (b > 0 && a < kMinInt + b)) {
        return false;
    }
    out = a - b;
    return true;
}

bool checked_multiply(int64_t a, int64_t b, int64_t& out) {
    if (a > 0) {
        if ((b > 0 && a > kMaxInt / b) || (b <= 0 && b < kMinInt / a)) {
            return false;
        }
    } else if (a < 0) {
        if ((b > 0 && a < kMinInt / b) || (b < 0 && b < kMaxInt / a)) {
            return false;
        }
    }
    out = a * b;
    return true;
}

int64_t int_modulo(int64_t a, int64_t b) {
    if (b == -1) {
        return 0;
    }
    int64_t remainder = a % b;
    if (remainder != 0 && (remainder < 0) != (b < 0)) {
        remainder += b;
    }
    return remainder;
}

double float_modulo(double a, double b) {
    double remainder = std::fmod(a, b);
    if (remainder != 0.0) {
        if ((remainder < 0.0) != (b < 0.0)) {
            remainder += b;
        }
        return remainder;
    }
    return std::copysign(0.0, b);
}

// CPython float_floor_div through float_divmod (rule 16).
double float_floor_divide(double a, double b) {
    const double mod = std::fmod(a, b);
    double div = (a - mod) / b;
    if (mod != 0.0 && (b < 0.0) != (mod < 0.0)) {
        div -= 1.0;
    }
    if (div != 0.0) {
        double floor_div = std::floor(div);
        if (div - floor_div > 0.5) {
            floor_div += 1.0;
        }
        return floor_div;
    }
    return std::copysign(0.0, a / b);
}

// Exponentiation by squaring with checked multiplication (rule 17).
Status int_power(int64_t base, int64_t exponent, Value& out, ErrorInfo& error) {
    int64_t result = 1;
    int64_t factor = base;
    int64_t remaining = exponent;
    while (remaining > 0) {
        if ((remaining & 1) == 1 && !checked_multiply(result, factor, result)) {
            return int_overflow(error, EffectOp::Power, base, exponent);
        }
        remaining >>= 1;
        if (remaining > 0 && !checked_multiply(factor, factor, factor)) {
            return int_overflow(error, EffectOp::Power, base, exponent);
        }
    }
    out = Value::from_int(result);
    return Status::Ok;
}

bool is_finite(double value) { return std::isfinite(value); }

// The Float cases of rule 17, in order.
Status float_power(double a, double b, Value& out, ErrorInfo& error) {
    if (b == 0.0 || a == 1.0 || (a == -1.0 && std::isinf(b))) {
        out = Value::from_float(1.0);
        return Status::Ok;
    }
    if (a == 0.0 && b < 0.0) {
        return divide_by_zero(error, EffectOp::Power, "Cannot raise zero to a negative power");
    }
    const bool finite = is_finite(a) && is_finite(b);
    if (a < 0.0 && finite && b != std::floor(b)) {
        fail(error, Status::Type, OperatorKind::Effect, static_cast<int32_t>(EffectOp::Power));
        error.left_kind = static_cast<int32_t>(ValueKind::Float);
        error.right_kind = static_cast<int32_t>(ValueKind::Float);
        error.message.append("Operator '**' has no real result for base ");
        append_float(error.message, a);
        error.message.append(" and exponent ");
        append_float(error.message, b);
        error.message.append(".");
        return Status::Type;
    }
    const double result = std::pow(a, b);
    if (std::isinf(result) && finite) {
        fail(error, Status::Overflow, OperatorKind::Effect, static_cast<int32_t>(EffectOp::Power));
        error.message.append("Operator '**' overflows a double: ");
        append_float(error.message, a);
        error.message.append(" ** ");
        append_float(error.message, b);
        error.message.append(".");
        return Status::Overflow;
    }
    out = Value::from_float(result);
    return Status::Ok;
}

bool is_zero(const Value& operand) {
    return operand.kind() == ValueKind::Int ? operand.as_int() == 0 : operand.as_float() == 0.0;
}

Status arithmetic(const Value& current, EffectOp op, const Value& operand, Value& out, ErrorInfo& error) {
    const bool both_int = current.kind() == ValueKind::Int && operand.kind() == ValueKind::Int;
    const int64_t a = current.as_int();
    const int64_t b = operand.as_int();
    const double x = current.to_double();
    const double y = operand.to_double();
    int64_t result = 0;
    switch (op) {
        case EffectOp::Add:
            if (!both_int) {
                out = Value::from_float(x + y);
            } else if (checked_add(a, b, result)) {
                out = Value::from_int(result);
            } else {
                return int_overflow(error, op, a, b);
            }
            return Status::Ok;
        case EffectOp::Subtract:
            if (!both_int) {
                out = Value::from_float(x - y);
            } else if (checked_subtract(a, b, result)) {
                out = Value::from_int(result);
            } else {
                return int_overflow(error, op, a, b);
            }
            return Status::Ok;
        case EffectOp::Multiply:
            if (!both_int) {
                out = Value::from_float(x * y);
            } else if (checked_multiply(a, b, result)) {
                out = Value::from_int(result);
            } else {
                return int_overflow(error, op, a, b);
            }
            return Status::Ok;
        case EffectOp::Divide:
            if (is_zero(operand)) {
                return divide_by_zero(error, op, "Cannot divide by zero");
            }
            out = Value::from_float(x / y);
            return Status::Ok;
        case EffectOp::Modulo:
            if (is_zero(operand)) {
                return divide_by_zero(error, op, "Cannot modulo by zero");
            }
            out = both_int ? Value::from_int(int_modulo(a, b)) : Value::from_float(float_modulo(x, y));
            return Status::Ok;
        case EffectOp::FloorDivide:
            if (is_zero(operand)) {
                return divide_by_zero(error, op, "Cannot floor-divide by zero");
            }
            if (!both_int) {
                out = Value::from_float(float_floor_divide(x, y));
                return Status::Ok;
            }
            if (a == kMinInt && b == -1) {
                return int_overflow(error, op, a, b);
            }
            result = a / b;
            if (a % b != 0 && (a < 0) != (b < 0)) {
                result -= 1;
            }
            out = Value::from_int(result);
            return Status::Ok;
        default: return both_int && b >= 0 ? int_power(a, b, out, error) : float_power(x, y, out, error);
    }
}

}  // namespace

std::string_view kind_name(ValueKind kind) {
    const auto index = static_cast<std::size_t>(kind);
    return index < kKindNames.size() ? kKindNames[index] : std::string_view();
}

bool Value::strict_equals(const Value& other) const {
    if (kind_ != other.kind_) {
        return false;
    }
    if (kind_ == ValueKind::Float) {
        const double a = as_float();
        const double b = other.as_float();
        return a == b || (std::isnan(a) && std::isnan(b));
    }
    return bits_ == other.bits_;
}

uint64_t Value::hash() const {
    uint64_t payload = static_cast<uint64_t>(bits_);
    if (kind_ == ValueKind::Float) {
        const double value = as_float();
        payload = std::isnan(value) ? kNaNHash : (value == 0.0 ? 0 : payload);
    }
    return (static_cast<uint64_t>(kind_) * kKindHashFactor) ^ payload;
}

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
    if (!left.is_number() || !right.is_number()) {
        return left.kind() == right.kind() && left.as_int() == right.as_int();
    }
    return order_numbers(left, right) == Ordering::Equal;
}

Status compare_values(const Value& current, ConditionOp op, const Value& expected, bool& out, ErrorInfo& error) {
    if (!is_condition_op(static_cast<int32_t>(op))) {
        return fail(error, Status::Argument, OperatorKind::Condition, static_cast<int32_t>(op));
    }
    if (op == ConditionOp::Equal || op == ConditionOp::NotEqual) {
        out = values_equal(current, expected) == (op == ConditionOp::Equal);
        return Status::Ok;
    }
    if (!current.is_number() || !expected.is_number()) {
        return numeric_error(error, OperatorKind::Condition, static_cast<int32_t>(op), to_symbol(op), current,
                             expected);
    }
    const Ordering o = order_numbers(current, expected);
    switch (op) {
        case ConditionOp::Greater: out = o == Ordering::Greater; break;
        case ConditionOp::Less: out = o == Ordering::Less; break;
        case ConditionOp::GreaterOrEqual: out = o == Ordering::Greater || o == Ordering::Equal; break;
        default: out = o == Ordering::Less || o == Ordering::Equal; break;
    }
    return Status::Ok;
}

Status apply_operator(const Value& current, EffectOp op, const Value& operand, Value& out, ErrorInfo& error) {
    switch (op) {
        case EffectOp::Set: out = operand; return Status::Ok;
        case EffectOp::Not:
            if (current.kind() != ValueKind::Bool) {
                fail(error, Status::Type, OperatorKind::Effect, static_cast<int32_t>(op));
                error.left_kind = static_cast<int32_t>(current.kind());
                error.message.append("Operator 'not' requires a Bool value. Got ")
                    .append(kind_name(current.kind()))
                    .append(".");
                return Status::Type;
            }
            out = Value::from_bool(!current.as_bool());
            return Status::Ok;
        default: break;
    }
    if (!is_effect_op(static_cast<int32_t>(op))) {
        return fail(error, Status::Argument, OperatorKind::Effect, static_cast<int32_t>(op));
    }
    if (!current.is_number() || !operand.is_number()) {
        return numeric_error(error, OperatorKind::Effect, static_cast<int32_t>(op), to_symbol(op), current, operand);
    }
    return arithmetic(current, op, operand, out, error);
}

}  // namespace htn
