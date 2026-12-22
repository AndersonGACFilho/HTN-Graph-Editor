#include "htn/conditions.hpp"

namespace htn {

Status evaluate(const Condition& condition, const WorldState& state, bool& satisfied, ErrorInfo& error) {
    const Value* current = state.find(condition.key);
    if (current == nullptr) {
        satisfied = false;
        return Status::Ok;
    }
    const Status status = compare_values(*current, condition.op, condition.expected, satisfied, error);
    if (status != Status::Ok) {
        error.key = condition.key;
    }
    return status;
}

Status apply(const Effect& effect, WorldState& state, ErrorInfo& error) {
    if (effect.op == EffectOp::Set) {
        state.set(effect.key, effect.operand);
        return Status::Ok;
    }
    const Value* found = state.find(effect.key);
    if (found == nullptr && !effect.has_default) {
        // C# MissingWorldKeyException.
        error = ErrorInfo{};
        error.code = Status::MissingKey;
        error.key = effect.key;
        error.op = static_cast<int32_t>(effect.op);
        error.op_kind = OperatorKind::Effect;
        error.message.append("Cannot apply operator '")
            .append(to_symbol(effect.op))
            .append("' to missing world state key '")
            .append(state.symbols().keys.text(effect.key))
            .append("' without a Default.");
        return Status::MissingKey;
    }
    Value result;
    const Status status =
        apply_operator(found != nullptr ? *found : effect.default_value, effect.op, effect.operand, result, error);
    if (status != Status::Ok) {
        error.key = effect.key;
        return status;
    }
    state.set(effect.key, result);
    return Status::Ok;
}

}  // namespace htn
