#include "htn/conditions.hpp"

#include <utility>

#include "htn/text.hpp"

namespace htn {
namespace {

bool is_ordering(ConditionOp op) {
    return op == ConditionOp::Greater || op == ConditionOp::Less || op == ConditionOp::GreaterOrEqual
           || op == ConditionOp::LessOrEqual;
}

Status argument(ErrorInfo& error, ArgumentKind kind) {
    error = ErrorInfo{};
    error.code = Status::Argument;
    error.argument = kind;
    return Status::Argument;
}

}  // namespace

Status make_condition(const Symbols& symbols, KeyId key, int32_t op, const Value& expected, Condition& out,
                      ErrorInfo& error) {
    if (!is_condition_op(op)) {
        argument(error, ArgumentKind::Operator);
        error.op = op;
        error.op_kind = OperatorKind::Condition;
        error.message.assign("Invalid condition operator");
        return Status::Argument;
    }
    if (!symbols.keys.contains(key)) {
        return argument(error, ArgumentKind::Key);
    }
    if (expected.kind() == ValueKind::String && !symbols.strings.contains(expected.as_string())) {
        return argument(error, ArgumentKind::Value);
    }
    const auto condition_op = static_cast<ConditionOp>(op);
    if (is_ordering(condition_op) && !expected.is_number()) {
        error = ErrorInfo{};
        error.code = Status::Type;
        error.key = key;
        error.op = op;
        error.op_kind = OperatorKind::Condition;
        error.right_kind = static_cast<int32_t>(expected.kind());
        error.message.append("Operator '")
            .append(to_symbol(condition_op))
            .append("' requires a numeric expected value for key '")
            .append(symbols.keys.text(key))
            .append("'. Got ")
            .append(kind_name(expected.kind()))
            .append(".");
        return Status::Type;
    }
    out = Condition{key, condition_op, expected};
    return Status::Ok;
}

bool equals(const Condition& left, const Condition& right) {
    return left.key == right.key && left.op == right.op && left.expected.strict_equals(right.expected);
}

void append_literal(std::string& out, const Value& value, const Symbols& symbols) {
    switch (value.kind()) {
        case ValueKind::Bool: out.append(value.as_bool() ? "true" : "false"); break;
        case ValueKind::Int: append_int(out, value.as_int()); break;
        case ValueKind::Float: append_float(out, value.as_float()); break;
        default: out.append("\"").append(symbols.strings.text(value.as_string())).append("\""); break;
    }
}

void append_text(std::string& out, const Condition& condition, const Symbols& symbols) {
    out.append(symbols.keys.text(condition.key)).append(" ").append(to_symbol(condition.op)).append(" ");
    append_literal(out, condition.expected, symbols);
}

Status evaluate(const Condition& condition, const WorldState& state, bool& satisfied, ErrorInfo& error) {
    const Value* current = state.find(condition.key);
    if (current == nullptr) {
        satisfied = false;
        return Status::Ok;
    }
    const Status status = compare_values(*current, condition.op, condition.expected, satisfied, error);
    if (status != Status::Ok) {
        // C# rethrows the world value error as "Condition '<condition>': <message>".
        std::string message = "Condition '";
        append_text(message, condition, state.symbols());
        message.append("': ").append(error.message);
        error.message = std::move(message);
        error.key = condition.key;
    }
    return status;
}

ConditionListBuilder& ConditionListBuilder::append(KeyId key, int32_t op, const Value& expected) {
    if (error_.code != Status::Ok) {
        return *this;
    }
    Condition condition;
    if (make_condition(*symbols_, key, op, expected, condition, error_) == Status::Ok) {
        conditions_.push_back(condition);
    }
    return *this;
}

}  // namespace htn
