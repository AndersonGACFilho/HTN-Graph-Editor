#include "htn/domain.hpp"

#include <utility>

namespace htn {
namespace {

bool is_segment_start(char c) { return c >= 'a' && c <= 'z'; }

bool is_segment_char(char c) { return is_segment_start(c) || (c >= '0' && c <= '9') || c == '_'; }

// Length of the task ID at the start of `text` (segments separated by '/'), or 0.
std::size_t task_id_length(std::string_view text) {
    std::size_t i = 0;
    while (true) {
        if (i >= text.size() || !is_segment_start(text[i])) {
            return 0;
        }
        ++i;
        while (i < text.size() && is_segment_char(text[i])) {
            ++i;
        }
        if (i < text.size() && text[i] == '/') {
            ++i;
            continue;
        }
        return i;
    }
}

}  // namespace

bool is_valid_task_id(std::string_view text) { return !text.empty() && task_id_length(text) == text.size(); }

bool is_valid_method_id(std::string_view text) {
    const std::size_t dot = text.rfind('.');
    if (dot == std::string_view::npos) {
        return false;
    }
    const std::string_view task = text.substr(0, dot);
    const std::string_view segment = text.substr(dot + 1);
    return is_valid_task_id(task) && !segment.empty() && segment.find('/') == std::string_view::npos
           && is_valid_task_id(segment);
}

Domain::Domain() = default;

Domain::~Domain() = default;

Status Domain::fail(Status code, int32_t element, ElementKind element_kind) {
    error_ = ErrorInfo{};
    error_.code = code;
    error_.element = element;
    error_.element_kind = element >= 0 ? element_kind : ElementKind::None;
    return code;
}

Status Domain::intern_key(std::string_view name, KeyId& out) {
    if (frozen_) {
        return fail(Status::Frozen);
    }
    const Status status = symbols_.keys.intern(name, out);
    return status == Status::Ok ? status : fail(status);
}

Status Domain::intern_string(std::string_view text, StringId& out) {
    if (frozen_) {
        return fail(Status::Frozen);
    }
    const Status status = symbols_.strings.intern(text, out);
    return status == Status::Ok ? status : fail(status);
}

Status Domain::add_task(std::string_view id, TaskKind kind, TaskId& out) {
    if (frozen_) {
        return fail(Status::Frozen);
    }
    if (!is_valid_task_id(id)) {
        return fail(Status::InvalidId);
    }
    std::string text(id);
    if (element_ids_.count(text) != 0) {
        return fail(Status::DuplicateId, element_ids_[text], ElementKind::Task);
    }
    const auto task = static_cast<TaskId>(tasks_.size());
    if (kind == TaskKind::Primitive) {
        tasks_.push_back(TaskEntry{kind, static_cast<int32_t>(primitives_.size())});
        primitives_.push_back(Primitive{text, {}, {}});
    } else {
        tasks_.push_back(TaskEntry{kind, static_cast<int32_t>(compounds_.size())});
        compounds_.push_back(Compound{text, {}});
    }
    element_ids_.emplace(std::move(text), task);
    out = task;
    return Status::Ok;
}

Status Domain::add_primitive(std::string_view id, TaskId& out) { return add_task(id, TaskKind::Primitive, out); }

Status Domain::add_compound(std::string_view id, TaskId& out) { return add_task(id, TaskKind::Compound, out); }

Status Domain::add_method(TaskId compound, std::string_view id, MethodId& out) {
    if (frozen_) {
        return fail(Status::Frozen);
    }
    if (!is_kind(compound, TaskKind::Compound)) {
        return fail(Status::Argument, compound, ElementKind::Task);
    }
    const std::string& owner = task_id(compound);
    if (!is_valid_method_id(id) || id.size() <= owner.size() || id.substr(0, owner.size()) != owner
        || id[owner.size()] != '.') {
        return fail(Status::InvalidId, compound, ElementKind::Task);
    }
    std::string text(id);
    if (element_ids_.count(text) != 0) {
        return fail(Status::DuplicateId, element_ids_[text], ElementKind::Method);
    }
    const auto method = static_cast<MethodId>(methods_.size());
    methods_.push_back(Method{text, compound, {}, {}});
    compounds_[static_cast<std::size_t>(tasks_[static_cast<std::size_t>(compound)].index)].methods.push_back(method);
    element_ids_.emplace(std::move(text), method);
    out = method;
    return Status::Ok;
}

Primitive& Domain::primitive_mut(TaskId task) {
    return primitives_[static_cast<std::size_t>(tasks_[static_cast<std::size_t>(task)].index)];
}

const Primitive& Domain::primitive(TaskId task) const {
    return primitives_[static_cast<std::size_t>(tasks_[static_cast<std::size_t>(task)].index)];
}

const Compound& Domain::compound(TaskId task) const {
    return compounds_[static_cast<std::size_t>(tasks_[static_cast<std::size_t>(task)].index)];
}

const std::string& Domain::task_id(TaskId task) const {
    const TaskEntry& entry = tasks_[static_cast<std::size_t>(task)];
    return entry.kind == TaskKind::Primitive ? primitives_[static_cast<std::size_t>(entry.index)].id
                                             : compounds_[static_cast<std::size_t>(entry.index)].id;
}

Status Domain::add_primitive_condition(TaskId primitive, const Condition& condition) {
    if (frozen_) {
        return fail(Status::Frozen);
    }
    if (!is_kind(primitive, TaskKind::Primitive) || !is_key(condition.key)
        || !is_condition_op(static_cast<int32_t>(condition.op)) || !is_valid_value(condition.expected)) {
        return fail(Status::Argument, primitive, ElementKind::Task);
    }
    primitive_mut(primitive).conditions.push_back(condition);
    return Status::Ok;
}

Status Domain::add_primitive_effect(TaskId primitive, const Effect& effect) {
    if (frozen_) {
        return fail(Status::Frozen);
    }
    if (!is_kind(primitive, TaskKind::Primitive) || !is_key(effect.key)
        || !is_effect_op(static_cast<int32_t>(effect.op)) || !is_valid_value(effect.operand)
        || (effect.has_default && !is_valid_value(effect.default_value))) {
        return fail(Status::Argument, primitive, ElementKind::Task);
    }
    primitive_mut(primitive).effects.push_back(effect);
    return Status::Ok;
}

Status Domain::add_method_condition(MethodId method, const Condition& condition) {
    if (frozen_) {
        return fail(Status::Frozen);
    }
    if (!is_method(method) || !is_key(condition.key) || !is_condition_op(static_cast<int32_t>(condition.op))
        || !is_valid_value(condition.expected)) {
        return fail(Status::Argument, method, ElementKind::Method);
    }
    methods_[static_cast<std::size_t>(method)].preconditions.push_back(Precondition{condition, nullptr});
    return Status::Ok;
}

Status Domain::add_method_free_logic(MethodId method, std::unique_ptr<FreeLogic> free_logic) {
    if (frozen_) {
        return fail(Status::Frozen);
    }
    if (!is_method(method) || !free_logic) {
        return fail(Status::Argument, method, ElementKind::Method);
    }
    methods_[static_cast<std::size_t>(method)].preconditions.push_back(Precondition{Condition{}, free_logic.get()});
    free_logic_.push_back(std::move(free_logic));
    return Status::Ok;
}

Status Domain::add_method_subtask(MethodId method, TaskId task) {
    if (frozen_) {
        return fail(Status::Frozen);
    }
    if (!is_method(method) || !is_task(task)) {
        return fail(Status::Argument, method, ElementKind::Method);
    }
    methods_[static_cast<std::size_t>(method)].subtasks.push_back(task);
    return Status::Ok;
}

}  // namespace htn
