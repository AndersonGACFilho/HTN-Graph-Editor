// Domain: interned keys, primitive and compound tasks, methods. Built once, then frozen
// and shared read-only.
#pragma once

#include <cstddef>
#include <cstdint>
#include <memory>
#include <string>
#include <string_view>
#include <unordered_map>
#include <vector>

#include "htn/conditions.hpp"
#include "htn/status.hpp"
#include "htn/string_pool.hpp"

namespace htn {

/** Dense id of a task (primitive or compound). */
using TaskId = int32_t;

/** Dense id of a method, unique in the domain. */
using MethodId = int32_t;

/** Kind of a task. */
enum class TaskKind : int32_t {
    Primitive = 0,
    Compound = 1,
};

/** One method precondition: a data condition or free logic, evaluated in declaration order. */
struct Precondition {
    Condition condition;
    const FreeLogic* free_logic = nullptr;
};

/** A primitive task: preconditions, then effects in order. */
struct Primitive {
    std::string id;
    std::vector<Condition> conditions;
    std::vector<Effect> effects;
};

/** A method of a compound: preconditions and ordered subtasks (references to tasks). */
struct Method {
    std::string id;
    TaskId compound = -1;
    std::vector<Precondition> preconditions;
    std::vector<TaskId> subtasks;
};

/** A compound task: its methods in port order. */
struct Compound {
    std::string id;
    std::vector<MethodId> methods;
};

/**
 * Builder and frozen domain in one type. Every add_* returns Ok or a Status with details in
 * last_error(); once frozen, every add_* returns Frozen. Ids are stable IDs:
 * `[a-z][a-z0-9_]*` segments separated by '/', methods `<compound>.<segment>`.
 */
class Domain {
public:
    Domain();
    ~Domain();
    Domain(const Domain&) = delete;
    Domain& operator=(const Domain&) = delete;

    /** Interns a key name (any text, the empty one included) and returns its id; interning twice returns the same id.
     */
    Status intern_key(std::string_view name, KeyId& out);

    /**
     * Interns a String literal (any text) and returns its id, 0 to N-1 in interning order;
     * interning twice returns the same id. States intern other texts above N.
     */
    Status intern_string(std::string_view text, StringId& out);

    /** Adds a primitive task. */
    Status add_primitive(std::string_view id, TaskId& out);

    /** Adds a compound task. */
    Status add_compound(std::string_view id, TaskId& out);

    /** Adds a method to `compound`; `id` must be `<compound id>.<segment>`. */
    Status add_method(TaskId compound, std::string_view id, MethodId& out);

    /** Appends a precondition to a primitive. */
    Status add_primitive_condition(TaskId primitive, const Condition& condition);

    /** Appends an effect to a primitive. */
    Status add_primitive_effect(TaskId primitive, const Effect& effect);

    /** Appends a data precondition to a method. */
    Status add_method_condition(MethodId method, const Condition& condition);

    /** Appends a free-logic precondition to a method; the domain takes ownership. */
    Status add_method_free_logic(MethodId method, std::unique_ptr<FreeLogic> free_logic);

    /** Appends a subtask reference to a method. */
    Status add_method_subtask(MethodId method, TaskId task);

    /** Freezes the domain; it is then read-only and may be shared by planners on any thread. */
    void freeze() { frozen_ = true; }

    /** True once frozen. */
    bool frozen() const { return frozen_; }

    /** Details of the last failed add_*. */
    const ErrorInfo& last_error() const { return error_; }

    /** Number of interned keys. */
    std::size_t key_count() const { return static_cast<std::size_t>(symbols_.keys.size()); }

    /** Key names and String literals; states of this domain read them. */
    const Symbols& symbols() const { return symbols_; }

    /** Number of tasks. */
    std::size_t task_count() const { return tasks_.size(); }

    /** Number of methods. */
    std::size_t method_count() const { return methods_.size(); }

    /** True when `task` is a valid task id. */
    bool is_task(TaskId task) const { return task >= 0 && static_cast<std::size_t>(task) < tasks_.size(); }

    /** True when `method` is a valid method id. */
    bool is_method(MethodId method) const { return method >= 0 && static_cast<std::size_t>(method) < methods_.size(); }

    /** Kind of a valid task. */
    TaskKind kind(TaskId task) const { return tasks_[static_cast<std::size_t>(task)].kind; }

    /** The primitive behind a valid primitive task id. */
    const Primitive& primitive(TaskId task) const;

    /** The compound behind a valid compound task id. */
    const Compound& compound(TaskId task) const;

    /** A valid method. */
    const Method& method(MethodId method) const { return methods_[static_cast<std::size_t>(method)]; }

    /** Stable ID of a valid task. */
    const std::string& task_id(TaskId task) const;

    /** Name of a valid key. */
    std::string_view key_name(KeyId key) const { return symbols_.keys.text(key); }

private:
    struct TaskEntry {
        TaskKind kind;
        int32_t index;
    };

    Status fail(Status code, int32_t element = -1, ElementKind element_kind = ElementKind::None);
    Status add_task(std::string_view id, TaskKind kind, TaskId& out);
    bool is_key(KeyId key) const { return symbols_.keys.contains(key); }
    bool is_valid_value(const Value& value) const {
        return value.kind() != ValueKind::String || symbols_.strings.contains(value.as_string());
    }
    bool is_kind(TaskId task, TaskKind kind) const {
        return is_task(task) && tasks_[static_cast<std::size_t>(task)].kind == kind;
    }
    Primitive& primitive_mut(TaskId task);

    Symbols symbols_;
    std::unordered_map<std::string, int32_t> element_ids_;
    std::vector<TaskEntry> tasks_;
    std::vector<Primitive> primitives_;
    std::vector<Compound> compounds_;
    std::vector<Method> methods_;
    std::vector<std::unique_ptr<FreeLogic>> free_logic_;
    ErrorInfo error_;
    bool frozen_ = false;
};

/** True when `text` is a valid task ID. */
bool is_valid_task_id(std::string_view text);

/** True when `text` is a valid method ID. */
bool is_valid_method_id(std::string_view text);

}  // namespace htn
