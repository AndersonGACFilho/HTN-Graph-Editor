#include "htn/conditions.hpp"

#include <limits>

namespace htn {
namespace {

Status type_error(ErrorInfo& error, KeyId key, OperatorKind op_kind, int32_t op, const Value& left,
                  const Value& right) {
    error = ErrorInfo{};
    error.code = Status::Type;
    error.key = key;
    error.op = op;
    error.op_kind = op_kind;
    error.left_kind = static_cast<int32_t>(left.kind());
    error.right_kind = static_cast<int32_t>(right.kind());
    return Status::Type;
}

}  // namespace

bool is_condition_op(int32_t op) {
    return op >= static_cast<int32_t>(ConditionOp::Equal) && op <= static_cast<int32_t>(ConditionOp::LessOrEqual);
}

bool is_effect_op(int32_t op) {
    return op >= static_cast<int32_t>(EffectOp::Set) && op <= static_cast<int32_t>(EffectOp::Subtract);
}

Status evaluate(const Condition& condition, const WorldState& state, bool& satisfied, ErrorInfo& error) {
    const Value* current = state.find(condition.key);
    if (current == nullptr) {
        satisfied = false;
        return Status::Ok;
    }
    switch (condition.op) {
        case ConditionOp::Equal:
            satisfied = values_equal(*current, condition.expected);
            return Status::Ok;
        case ConditionOp::NotEqual:
            satisfied = !values_equal(*current, condition.expected);
            return Status::Ok;
        default:
            break;
    }
    if (!current->is_number() || !condition.expected.is_number()) {
        return type_error(error, condition.key, OperatorKind::Condition, static_cast<int32_t>(condition.op), *current,
                          condition.expected);
    }
    const Ordering o = order_numbers(*current, condition.expected);
    switch (condition.op) {
        case ConditionOp::Greater: satisfied = o == Ordering::Greater; break;
        case ConditionOp::Less: satisfied = o == Ordering::Less; break;
        case ConditionOp::GreaterOrEqual: satisfied = o == Ordering::Greater || o == Ordering::Equal; break;
        default: satisfied = o == Ordering::Less || o == Ordering::Equal; break;
    }
    return Status::Ok;
}

Status apply(const Effect& effect, WorldState& state, ErrorInfo& error) {
    if (effect.op == EffectOp::Set) {
        state.set(effect.key, effect.operand);
        return Status::Ok;
    }
    const Value* found = state.find(effect.key);
    if (found == nullptr && !effect.has_default) {
        error = ErrorInfo{};
        error.code = Status::MissingKey;
        error.key = effect.key;
        error.op = static_cast<int32_t>(effect.op);
        error.op_kind = OperatorKind::Effect;
        return Status::MissingKey;
    }
    const Value current = found != nullptr ? *found : effect.default_value;
    const Value& operand = effect.operand;
    if (!current.is_number() || !operand.is_number()) {
        return type_error(error, effect.key, OperatorKind::Effect, static_cast<int32_t>(effect.op), current, operand);
    }
    const bool add = effect.op == EffectOp::Add;
    if (current.kind() == ValueKind::Int && operand.kind() == ValueKind::Int) {
        const int64_t a = current.as_int();
        const int64_t b = operand.as_int();
        constexpr int64_t kMax = std::numeric_limits<int64_t>::max();
        constexpr int64_t kMin = std::numeric_limits<int64_t>::min();
        const bool overflow = add ? ((b > 0 && a > kMax - b) || (b < 0 && a < kMin - b))
                                  : ((b < 0 && a > kMax + b) || (b > 0 && a < kMin + b));
        if (overflow) {
            error = ErrorInfo{};
            error.code = Status::Overflow;
            error.key = effect.key;
            error.op = static_cast<int32_t>(effect.op);
            error.op_kind = OperatorKind::Effect;
            error.a = a;
            error.b = b;
            return Status::Overflow;
        }
        state.set(effect.key, Value::from_int(add ? a + b : a - b));
        return Status::Ok;
    }
    const double x = current.kind() == ValueKind::Int ? static_cast<double>(current.as_int()) : current.as_float();
    const double y = operand.kind() == ValueKind::Int ? static_cast<double>(operand.as_int()) : operand.as_float();
    state.set(effect.key, Value::from_float(add ? x + y : x - y));
    return Status::Ok;
}

}  // namespace htn
