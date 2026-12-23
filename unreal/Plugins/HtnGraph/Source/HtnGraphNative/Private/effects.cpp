#include "htn/effects.hpp"

#include <utility>

#include "htn/conditions.hpp"
#include "htn/text.hpp"

namespace htn {
namespace {

bool is_division(EffectOp op) {
    return op == EffectOp::Divide || op == EffectOp::Modulo || op == EffectOp::FloorDivide;
}

// C# Effect.IsZero for a number: Int 0, Float 0.0 or -0.0.
bool is_zero(const Value& value) {
    return value.kind() == ValueKind::Int ? value.as_int() == 0 : value.as_float() == 0.0;
}

Status argument(ErrorInfo& error, ArgumentKind kind) {
    error = ErrorInfo{};
    error.code = Status::Argument;
    error.argument = kind;
    return Status::Argument;
}

Status not_a_number(ErrorInfo& error, const Symbols& symbols, KeyId key, EffectOp op, const Value& value) {
    error = ErrorInfo{};
    error.code = Status::Type;
    error.key = key;
    error.op = static_cast<int32_t>(op);
    error.op_kind = OperatorKind::Effect;
    error.right_kind = static_cast<int32_t>(value.kind());
    error.message.append("Operator '")
        .append(to_symbol(op))
        .append("' requires a numeric value for key '")
        .append(symbols.keys.text(key))
        .append("'. Got ")
        .append(kind_name(value.kind()))
        .append(".");
    return Status::Type;
}

bool is_literal(const Symbols& symbols, const Value& value) {
    return value.kind() != ValueKind::String || symbols.strings.contains(value.as_string());
}

Status invalid_type(ErrorInfo& error, int32_t type) {
    argument(error, ArgumentKind::Type);
    error.a = type;
    error.message.assign("Invalid effect type");
    return Status::Argument;
}

}  // namespace

Status make_effect(const Symbols& symbols, KeyId key, int32_t op, const Value& operand,
                   const std::optional<Value>& default_value, Effect& out, ErrorInfo& error) {
    if (!is_effect_op(op)) {
        argument(error, ArgumentKind::Operator);
        error.op = op;
        error.op_kind = OperatorKind::Effect;
        error.message.assign("Invalid effect operator");
        return Status::Argument;
    }
    if (!symbols.keys.contains(key)) {
        return argument(error, ArgumentKind::Key);
    }
    if (!is_literal(symbols, operand)) {
        return argument(error, ArgumentKind::Value);
    }
    if (default_value.has_value() && !is_literal(symbols, *default_value)) {
        return argument(error, ArgumentKind::Default);
    }
    const auto effect_op = static_cast<EffectOp>(op);
    switch (effect_op) {
        case EffectOp::Set:
            if (default_value.has_value()) {
                argument(error, ArgumentKind::Default);
                error.key = key;
                error.message.append("Operator '=' does not use a Default (key '")
                    .append(symbols.keys.text(key))
                    .append("').");
                return Status::Argument;
            }
            break;
        case EffectOp::Not:
            if (default_value.has_value() && default_value->kind() != ValueKind::Bool) {
                error = ErrorInfo{};
                error.code = Status::Type;
                error.key = key;
                error.op = op;
                error.op_kind = OperatorKind::Effect;
                error.right_kind = static_cast<int32_t>(default_value->kind());
                error.message.append("Operator 'not' requires a Bool default for key '")
                    .append(symbols.keys.text(key))
                    .append("'. Got ")
                    .append(kind_name(default_value->kind()))
                    .append(".");
                return Status::Type;
            }
            break;
        default:
            if (!operand.is_number()) {
                return not_a_number(error, symbols, key, effect_op, operand);
            }
            if (default_value.has_value() && !default_value->is_number()) {
                return not_a_number(error, symbols, key, effect_op, *default_value);
            }
            if (is_division(effect_op) && is_zero(operand)) {
                argument(error, ArgumentKind::Value);
                error.key = key;
                error.op = op;
                error.op_kind = OperatorKind::Effect;
                error.message.append("Operator '")
                    .append(to_symbol(effect_op))
                    .append("' on key '")
                    .append(symbols.keys.text(key))
                    .append("' would divide by zero.");
                return Status::Argument;
            }
            break;
    }
    out = Effect{key, effect_op, operand, default_value.has_value(), default_value.value_or(Value())};
    return Status::Ok;
}

bool equals(const Effect& left, const Effect& right) {
    return left.key == right.key && left.op == right.op && left.operand.strict_equals(right.operand)
           && left.has_default == right.has_default
           && (!left.has_default || left.default_value.strict_equals(right.default_value));
}

void append_text(std::string& out, const Effect& effect, const Symbols& symbols) {
    if (effect.op == EffectOp::Not) {
        out.append("not ").append(symbols.keys.text(effect.key));
    } else {
        out.append(symbols.keys.text(effect.key)).append(" ").append(to_symbol(effect.op)).append(" ");
        append_literal(out, effect.operand, symbols);
    }
    if (effect.has_default) {
        out.append(" (default ");
        append_literal(out, effect.default_value, symbols);
        out.append(")");
    }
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
        if (status == Status::Type) {
            // C# rethrows the world value error as "Effect '<effect>': <message>".
            std::string message = "Effect '";
            append_text(message, effect, state.symbols());
            message.append("': ").append(error.message);
            error.message = std::move(message);
        }
        error.key = effect.key;
        return status;
    }
    state.set(effect.key, result);
    return Status::Ok;
}

EffectListBuilder& EffectListBuilder::append(KeyId key, int32_t op, const Value& operand,
                                             const std::optional<Value>& default_value) {
    if (error_.code != Status::Ok) {
        return *this;
    }
    Effect effect;
    if (make_effect(*symbols_, key, op, operand, default_value, effect, error_) == Status::Ok) {
        effects_.push_back(effect);
    }
    return *this;
}

EffectListBuilder& EffectListBuilder::add_effect(const Effect& effect) {
    return append(effect.key, static_cast<int32_t>(effect.op), effect.operand,
                  effect.has_default ? std::optional<Value>(effect.default_value) : std::nullopt);
}

bool is_effect_type(int32_t type) {
    return type == static_cast<int32_t>(EffectType::PlanOnly)
           || type == static_cast<int32_t>(EffectType::PlanAndExecute);
}

Status EffectSet::make(std::string_view name, int32_t type, std::span<const Effect> effects, EffectSet& out,
                       ErrorInfo& error) {
    const std::string_view trimmed = trim_whitespace(name);
    if (trimmed.empty()) {
        argument(error, ArgumentKind::Name);
        error.message.assign("Effect set name must not be empty");
        return Status::Argument;
    }
    if (!is_effect_type(type)) {
        return invalid_type(error, type);
    }
    EffectSet effect_set;
    effect_set.name_.assign(trimmed);
    effect_set.type_ = static_cast<EffectType>(type);
    effect_set.effects_.assign(effects.begin(), effects.end());
    out = std::move(effect_set);
    return Status::Ok;
}

Status EffectSet::make(std::string_view name, int32_t type, const EffectListBuilder& builder, EffectSet& out,
                       ErrorInfo& error) {
    if (builder.status() != Status::Ok) {
        error = builder.error();
        return error.code;
    }
    return make(name, type, builder.effects(), out, error);
}

Status EffectSet::make_opaque(std::string_view name, int32_t type, std::shared_ptr<const EffectLogic> logic,
                              FreeLogicKind kind, std::string_view origin, int32_t source_line, EffectSet& out,
                              ErrorInfo& error) {
    const std::string_view trimmed = trim_whitespace(name);
    if (trimmed.empty()) {
        if (kind == FreeLogicKind::Class) {
            argument(error, ArgumentKind::Logic);
            error.message.append("Effect set class '").append(origin).append("' has an empty Name");
        } else {
            argument(error, ArgumentKind::Name);
            error.message.assign("Effect set name must not be empty");
        }
        return Status::Argument;
    }
    if (!is_effect_type(type)) {
        return invalid_type(error, type);
    }
    if (logic == nullptr) {
        return argument(error, ArgumentKind::Logic);
    }
    EffectSet effect_set;
    if (kind == FreeLogicKind::Class) {
        effect_set.origin_ = FreeLogicOrigin::for_class(origin);
    } else if (FreeLogicOrigin::for_lambda(origin, source_line, effect_set.origin_, error) != Status::Ok) {
        return error.code;
    }
    effect_set.name_.assign(trimmed);
    effect_set.type_ = static_cast<EffectType>(type);
    effect_set.logic_ = std::move(logic);
    out = std::move(effect_set);
    return Status::Ok;
}

Status EffectSet::apply(WorldState& state, void* context, ErrorInfo& error) const {
    if (logic_ == nullptr) {
        for (const Effect& effect : effects_) {
            const Status status = htn::apply(effect, state, error);
            if (status != Status::Ok) {
                return status;
            }
        }
        return Status::Ok;
    }
    const int32_t before = state.trial_depth();
    const int32_t result = logic_->apply(state, context);
    if (result < 0) {
        error = ErrorInfo{};
        error.code = Status::Callback;
        error.a = result;
        return Status::Callback;
    }
    const int32_t after = state.trial_depth();
    if (after != before) {
        error = ErrorInfo{};
        error.code = Status::InvalidOperation;
        error.a = before;
        error.b = after;
        error.message.append("Free-logic effect set '").append(name_).append("' (");
        origin_.append_text(error.message);
        error.message.append(") changed the trial depth from ");
        append_int(error.message, before);
        error.message.append(" to ");
        append_int(error.message, after);
        error.message.append("; effects must not open or close trials.");
        return Status::InvalidOperation;
    }
    return Status::Ok;
}

bool EffectSet::equals(const EffectSet& other) const {
    if (name_ != other.name_ || type_ != other.type_ || is_opaque() != other.is_opaque()
        || effects_.size() != other.effects_.size()) {
        return false;
    }
    if (is_opaque()) {
        return origin_.equals(other.origin_) && logic_->equals(*other.logic_);
    }
    for (std::size_t i = 0; i < effects_.size(); ++i) {
        if (!htn::equals(effects_[i], other.effects_[i])) {
            return false;
        }
    }
    return true;
}

EffectSet EffectSet::with_name(std::string_view name, std::vector<Effect> effects) const {
    EffectSet copy = *this;
    copy.name_.assign(trim_whitespace(name));
    if (!is_opaque()) {
        copy.effects_ = std::move(effects);
    }
    return copy;
}

Status EffectLibrary::add(EffectSet effect_set, EffectSetId& out, ErrorInfo& error) {
    if (by_name_.count(effect_set.name()) != 0) {
        argument(error, ArgumentKind::Library);
        error.group_kind = GroupKind::EffectSet;
        error.message.append("Duplicate effect set name '").append(effect_set.name()).append("'");
        return Status::Argument;
    }
    const auto id = static_cast<EffectSetId>(effect_sets_.size());
    by_name_.emplace(effect_set.name(), id);
    effect_sets_.push_back(std::move(effect_set));
    out = id;
    return Status::Ok;
}

EffectSetId EffectLibrary::find(std::string_view name) const {
    const auto found = by_name_.find(std::string(name));
    return found == by_name_.end() ? -1 : found->second;
}

Status EffectLibrary::get(std::string_view name, EffectSetId& out, ErrorInfo& error) const {
    const EffectSetId id = find(name);
    if (id < 0) {
        error = ErrorInfo{};
        error.code = Status::NotFound;
        error.message.append("No effect set named '").append(name).append("'");
        return Status::NotFound;
    }
    out = id;
    return Status::Ok;
}

Status EffectLibrary::apply(EffectSetId id, WorldState& state, void* context, ErrorInfo& error) const {
    Status status = Status::Argument;
    if (contains(id)) {
        status = at(id).apply(state, context, error);
    } else {
        error = ErrorInfo{};
        error.code = Status::Argument;
    }
    if (status != Status::Ok) {
        error.group = id;
        error.group_kind = GroupKind::EffectSet;
    }
    return status;
}

}  // namespace htn
