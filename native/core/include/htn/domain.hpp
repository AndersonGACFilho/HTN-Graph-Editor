// Domain: interned keys and literals, its constraint and effect set libraries, primitive and
// compound tasks, methods. Built once, then frozen and shared read-only.
#pragma once

#include <cstddef>
#include <cstdint>
#include <memory>
#include <string>
#include <string_view>
#include <unordered_map>
#include <vector>

#include "htn/conditions.hpp"
#include "htn/constraints.hpp"
#include "htn/effects.hpp"
#include "htn/free_logic.hpp"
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

/** A primitive task: precondition constraints, then effect sets applied in order. */
struct Primitive {
    std::string id;
    std::vector<ConstraintId> preconditions;
    std::vector<EffectSetId> effect_sets;
};

/** A method of a compound: precondition constraints and ordered subtasks (references to tasks). */
struct Method {
    std::string id;
    TaskId compound = -1;
    std::vector<ConstraintId> preconditions;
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

    /**
     * Adds a data constraint built from `builder` (over this domain's symbols) to the constraint
     * library: the builder's first failure, then the checks of Constraint::make and
     * ConstraintLibrary::add; nothing is added on failure.
     */
    Status add_constraint(std::string_view name, const ConditionListBuilder& builder, ConstraintId& out);

    /**
     * Adds a free-logic constraint (Constraint::make_opaque, then ConstraintLibrary::add); the domain
     * shares the logic.
     */
    Status add_opaque_constraint(std::string_view name, std::shared_ptr<const ConstraintLogic> logic,
                                 FreeLogicKind kind, std::string_view origin, int32_t source_line, ConstraintId& out);

    /** Adds a constraint made over this domain's symbols (ConstraintLibrary::add). */
    Status add_constraint(Constraint constraint, ConstraintId& out);

    /**
     * Adds a data effect set built from `builder` to the effect set library: the builder's first
     * failure, then the checks of EffectSet::make and EffectLibrary::add.
     */
    Status add_effect_set(std::string_view name, int32_t type, const EffectListBuilder& builder, EffectSetId& out);

    /** Adds a free-logic effect set (EffectSet::make_opaque, then EffectLibrary::add). */
    Status add_opaque_effect_set(std::string_view name, int32_t type, std::shared_ptr<const EffectLogic> logic,
                                 FreeLogicKind kind, std::string_view origin, int32_t source_line, EffectSetId& out);

    /** Adds an effect set made over this domain's symbols (EffectLibrary::add). */
    Status add_effect_set(EffectSet effect_set, EffectSetId& out);

    /** Appends a precondition constraint, by reference, to a primitive. */
    Status add_primitive_constraint(TaskId primitive, ConstraintId constraint);

    /** Appends an effect set, by reference, to a primitive. */
    Status add_primitive_effect_set(TaskId primitive, EffectSetId effect_set);

    /** Appends a precondition constraint, by reference, to a method. */
    Status add_method_constraint(MethodId method, ConstraintId constraint);

    /** Appends a subtask reference to a method. */
    Status add_method_subtask(MethodId method, TaskId task);

    /** Freezes the domain; it is then read-only and may be shared by planners on any thread. */
    void freeze() { frozen_ = true; }

    /** True once frozen. */
    bool frozen() const { return frozen_; }

    /**
     * Records a failure found before a construction call reached the domain (the C ABI's malformed
     * values): Frozen when the domain is frozen, otherwise `code` with `argument`. Returns the status.
     */
    Status reject(Status code, ArgumentKind argument);

    /** Details of the last failed add_*. */
    const ErrorInfo& last_error() const { return error_; }

    /** Number of interned keys. */
    std::size_t key_count() const { return static_cast<std::size_t>(symbols_.keys.size()); }

    /** Key names and String literals; states of this domain read them. */
    const Symbols& symbols() const { return symbols_; }

    /** The constraint library: every constraint of the domain, by id and by name. */
    const ConstraintLibrary& constraints() const { return constraints_; }

    /** The effect set library: every effect set of the domain, by id and by name. */
    const EffectLibrary& effect_sets() const { return effect_sets_; }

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
    Status fail_with(const ErrorInfo& error);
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
    ConstraintLibrary constraints_;
    EffectLibrary effect_sets_;
    ErrorInfo error_;
    bool frozen_ = false;
};

/** True when `text` is a valid task ID. */
bool is_valid_task_id(std::string_view text);

/** True when `text` is a valid method ID. */
bool is_valid_method_id(std::string_view text);

}  // namespace htn
