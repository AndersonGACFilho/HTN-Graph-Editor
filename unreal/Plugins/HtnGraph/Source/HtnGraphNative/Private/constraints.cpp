#include "htn/constraints.hpp"

#include <algorithm>
#include <utility>

#include "htn/text.hpp"

namespace htn {
namespace {

Status blank_name(ErrorInfo& error, ArgumentKind kind) {
    error = ErrorInfo{};
    error.code = Status::Argument;
    error.argument = kind;
    return Status::Argument;
}

// Labels a failure with the constraint it came from.
Status in_group(Status status, ConstraintId id, ErrorInfo& error) {
    if (status != Status::Ok) {
        error.group = id;
        error.group_kind = GroupKind::Constraint;
    }
    return status;
}

Status unknown_constraint(ConstraintId id, ErrorInfo& error) {
    error = ErrorInfo{};
    error.code = Status::Argument;
    return in_group(Status::Argument, id, error);
}

}  // namespace

Status Constraint::make(std::string_view name, std::span<const Condition> conditions, Constraint& out,
                        ErrorInfo& error) {
    const std::string_view trimmed = trim_whitespace(name);
    if (trimmed.empty()) {
        blank_name(error, ArgumentKind::Name);
        error.message.assign("Constraint name must not be empty");
        return Status::Argument;
    }
    Constraint constraint;
    constraint.name_.assign(trimmed);
    constraint.conditions_.assign(conditions.begin(), conditions.end());
    out = std::move(constraint);
    return Status::Ok;
}

Status Constraint::make(std::string_view name, const ConditionListBuilder& builder, Constraint& out, ErrorInfo& error) {
    if (builder.status() != Status::Ok) {
        error = builder.error();
        return error.code;
    }
    return make(name, builder.conditions(), out, error);
}

Status Constraint::make_opaque(std::string_view name, std::shared_ptr<const ConstraintLogic> logic, FreeLogicKind kind,
                               std::string_view origin, int32_t source_line, Constraint& out, ErrorInfo& error) {
    const std::string_view trimmed = trim_whitespace(name);
    if (trimmed.empty()) {
        if (kind == FreeLogicKind::Class) {
            blank_name(error, ArgumentKind::Logic);
            error.message.append("Constraint class '").append(origin).append("' has an empty Name");
        } else {
            blank_name(error, ArgumentKind::Name);
            error.message.assign("Constraint name must not be empty");
        }
        return Status::Argument;
    }
    if (logic == nullptr) {
        return blank_name(error, ArgumentKind::Logic);
    }
    Constraint constraint;
    if (kind == FreeLogicKind::Class) {
        constraint.origin_ = FreeLogicOrigin::for_class(origin);
    } else if (FreeLogicOrigin::for_lambda(origin, source_line, constraint.origin_, error) != Status::Ok) {
        return error.code;
    }
    constraint.name_.assign(trimmed);
    constraint.logic_ = std::move(logic);
    out = std::move(constraint);
    return Status::Ok;
}

Status Constraint::check_logic(const WorldState& state, void* context, bool& satisfied, ErrorInfo& error) const {
    const int64_t before = state.version();
    const int32_t result = logic_->check(state, context);
    if (result < 0) {
        error = ErrorInfo{};
        error.code = Status::Callback;
        error.a = result;
        return Status::Callback;
    }
    if (state.version() != before) {
        error = ErrorInfo{};
        error.code = Status::InvalidOperation;
        error.message.append("Free-logic constraint '").append(name_).append("' (");
        origin_.append_text(error.message);
        error.message.append(") changed the world state; constraints must only read it.");
        return Status::InvalidOperation;
    }
    satisfied = result != 0;
    return Status::Ok;
}

Status Constraint::is_satisfied(const WorldState& state, void* context, bool& satisfied, ErrorInfo& error) const {
    if (logic_ != nullptr) {
        return check_logic(state, context, satisfied, error);
    }
    satisfied = true;
    for (const Condition& condition : conditions_) {
        const Status status = evaluate(condition, state, satisfied, error);
        if (status != Status::Ok || !satisfied) {
            return status;
        }
    }
    return Status::Ok;
}

Status Constraint::find_unsatisfied(ConstraintId id, const WorldState& state, void* context,
                                    std::vector<Unsatisfied>& out, ErrorInfo& error) const {
    bool satisfied = false;
    if (logic_ != nullptr) {
        const Status status = check_logic(state, context, satisfied, error);
        if (status == Status::Ok && !satisfied) {
            out.push_back(Unsatisfied{id, -1, false, Value()});
        }
        return status;
    }
    for (std::size_t i = 0; i < conditions_.size(); ++i) {
        const Condition& condition = conditions_[i];
        const Status status = evaluate(condition, state, satisfied, error);
        if (status != Status::Ok) {
            return status;
        }
        if (!satisfied) {
            const Value* actual = state.find(condition.key);
            out.push_back(
                Unsatisfied{id, static_cast<int32_t>(i), actual != nullptr, actual != nullptr ? *actual : Value()});
        }
    }
    return Status::Ok;
}

bool Constraint::equals(const Constraint& other) const {
    if (name_ != other.name_ || is_opaque() != other.is_opaque() || conditions_.size() != other.conditions_.size()) {
        return false;
    }
    if (is_opaque()) {
        return origin_.equals(other.origin_) && logic_->equals(*other.logic_);
    }
    for (std::size_t i = 0; i < conditions_.size(); ++i) {
        if (!htn::equals(conditions_[i], other.conditions_[i])) {
            return false;
        }
    }
    return true;
}

Constraint Constraint::with_name(std::string_view name, std::vector<Condition> conditions) const {
    Constraint copy = *this;
    copy.name_.assign(trim_whitespace(name));
    if (!is_opaque()) {
        copy.conditions_ = std::move(conditions);
    }
    return copy;
}

void append_text(std::string& out, const Unsatisfied& entry, const Constraint& constraint, const WorldState& state) {
    out.append(constraint.name());
    if (entry.is_opaque()) {
        out.append(": free logic not satisfied (");
        constraint.origin().append_text(out);
        out.append(")");
        return;
    }
    out.append(": ");
    append_text(out, constraint.conditions()[static_cast<std::size_t>(entry.condition)], state.symbols());
    if (!entry.has_actual) {
        out.append(" (missing)");
        return;
    }
    out.append(" (actual ");
    const bool quoted = entry.actual.kind() == ValueKind::String;
    if (quoted) {
        out.append("\"");
    }
    state.append_value_text(out, entry.actual);
    if (quoted) {
        out.append("\"");
    }
    out.append(")");
}

Status ConstraintLibrary::add(Constraint constraint, ConstraintId& out, ErrorInfo& error) {
    if (by_name_.count(constraint.name()) != 0) {
        error = ErrorInfo{};
        error.code = Status::Argument;
        error.argument = ArgumentKind::Library;
        error.group_kind = GroupKind::Constraint;
        error.message.append("Duplicate constraint name '").append(constraint.name()).append("'");
        return Status::Argument;
    }
    const auto id = static_cast<ConstraintId>(constraints_.size());
    by_name_.emplace(constraint.name(), id);
    constraints_.push_back(std::move(constraint));
    out = id;
    return Status::Ok;
}

ConstraintId ConstraintLibrary::find(std::string_view name) const {
    const auto found = by_name_.find(std::string(name));
    return found == by_name_.end() ? -1 : found->second;
}

Status ConstraintLibrary::get(std::string_view name, ConstraintId& out, ErrorInfo& error) const {
    const ConstraintId id = find(name);
    if (id < 0) {
        error = ErrorInfo{};
        error.code = Status::NotFound;
        error.message.append("No constraint named '").append(name).append("'");
        return Status::NotFound;
    }
    out = id;
    return Status::Ok;
}

Status are_satisfied(const ConstraintLibrary& library, std::span<const ConstraintId> ids, const WorldState& state,
                     void* context, bool& satisfied, ErrorInfo& error) {
    satisfied = true;
    for (const ConstraintId id : ids) {
        if (!library.contains(id)) {
            return unknown_constraint(id, error);
        }
        const Status status = library.at(id).is_satisfied(state, context, satisfied, error);
        if (status != Status::Ok || !satisfied) {
            return in_group(status, id, error);
        }
    }
    return Status::Ok;
}

Status find_unsatisfied(const ConstraintLibrary& library, std::span<const ConstraintId> ids, const WorldState& state,
                        void* context, std::vector<Unsatisfied>& out, ErrorInfo& error) {
    out.clear();
    return append_unsatisfied(library, ids, state, context, out, error);
}

Status append_unsatisfied(const ConstraintLibrary& library, std::span<const ConstraintId> ids, const WorldState& state,
                          void* context, std::vector<Unsatisfied>& out, ErrorInfo& error) {
    for (const ConstraintId id : ids) {
        if (!library.contains(id)) {
            return unknown_constraint(id, error);
        }
        const Status status = library.at(id).find_unsatisfied(id, state, context, out, error);
        if (status != Status::Ok) {
            return in_group(status, id, error);
        }
    }
    return Status::Ok;
}

Status find_unsatisfied_keys(const ConstraintLibrary& library, std::span<const ConstraintId> ids,
                             const WorldState& state, void* context, std::vector<KeyId>& out, ErrorInfo& error) {
    out.clear();
    for (const ConstraintId id : ids) {
        if (!library.contains(id)) {
            return unknown_constraint(id, error);
        }
        const Constraint& constraint = library.at(id);
        bool satisfied = false;
        if (constraint.is_opaque()) {
            // Evaluated for its errors and callbacks, as C# does; free logic adds no key.
            const Status status = constraint.is_satisfied(state, context, satisfied, error);
            if (status != Status::Ok) {
                return in_group(status, id, error);
            }
            continue;
        }
        for (const Condition& condition : constraint.conditions()) {
            const Status status = evaluate(condition, state, satisfied, error);
            if (status != Status::Ok) {
                return in_group(status, id, error);
            }
            if (!satisfied && std::find(out.begin(), out.end(), condition.key) == out.end()) {
                out.push_back(condition.key);
            }
        }
    }
    return Status::Ok;
}

}  // namespace htn
