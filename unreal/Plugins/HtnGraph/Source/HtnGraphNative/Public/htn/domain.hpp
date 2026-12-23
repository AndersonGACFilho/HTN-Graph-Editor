// The task model (C# PrimitiveTask, CompoundTask, Method and Domain, #11): compound tasks with their
// methods in port order, methods with preconditions, invariants and ordered subtasks, primitive
// tasks bound to an action, and the immutable domain that owns them with its keys, String literals,
// constraint library and effect set library. A domain is created whole, from a definition (the C#
// object graph) or by a DomainBuilder, and is then read-only and shared by every agent and thread.
#pragma once

#include <cstddef>
#include <cstdint>
#include <memory>
#include <optional>
#include <span>
#include <string>
#include <string_view>
#include <unordered_map>
#include <vector>

#include "htn/api.hpp"
#include "htn/conditions.hpp"
#include "htn/constraints.hpp"
#include "htn/effects.hpp"
#include "htn/stable_id.hpp"
#include "htn/status.hpp"
#include "htn/string_pool.hpp"
#include "htn/world_state.hpp"

namespace htn {

/** Kind of a task. Values equal the C ABI's HTN_TASK_* codes. */
enum class TaskKind : int32_t {
    Primitive = 0,
    Compound = 1,
};

/** A primitive or a compound by index (in a domain, or in a definition). */
struct TaskRef {
    TaskKind kind = TaskKind::Primitive;
    int32_t index = -1;

    friend bool operator==(const TaskRef&, const TaskRef&) = default;
};

/** A primitive task of a domain: a leaf bound to an action, with preconditions and effect sets. */
struct PrimitiveTask {
    /** Stable task ID, unique among primitives. */
    std::string id;
    /** Display name. */
    std::string name;
    /** Whether an action is bound; the validator reports a primitive without one. */
    bool has_action = false;
    /** Stable action ID when has_action. */
    std::string action_id;
    /** Constraints of the domain's library, in declaration order. */
    std::vector<ConstraintId> preconditions;
    /** Effect sets of the domain's library, in application order. */
    std::vector<EffectSetId> effect_sets;
};

/** A method of a domain: one way to decompose its compound. */
struct Method {
    /** Stable method ID ("compound.method", optionally qualified), unique in the domain. */
    std::string id;
    /** Display name. */
    std::string name;
    /** Index of the compound whose methods include it (the first one, in compound order). */
    int32_t compound = -1;
    /** Constraints that justify starting the method. */
    std::vector<ConstraintId> preconditions;
    /** Constraints that justify continuing the method. */
    std::vector<ConstraintId> invariants;
    /** Subtasks in port order. */
    std::vector<TaskRef> subtasks;
};

/** A compound task of a domain: its methods in port order. */
struct CompoundTask {
    /** Stable task ID, unique among compounds. */
    std::string id;
    /** Display name. */
    std::string name;
    /** Behavior tag: orders tool lists only; the planner ignores it. */
    bool is_behavior = false;
    /** Method indices in port order. */
    std::vector<int32_t> methods;
};

/** Data of a primitive task object (C# `new PrimitiveTask(...)`); IDs and names are trimmed when the domain is created.
 */
struct PrimitiveDefinition {
    std::string id;
    std::string name;
    /** The action ID, or none (C# null). */
    std::optional<std::string> action_id;
    /** Indices into DomainDefinition::constraints. */
    std::vector<int32_t> preconditions;
    /** Indices into DomainDefinition::effect_sets. */
    std::vector<int32_t> effect_sets;
};

/** Data of a method object (C# `new Method(...)`). */
struct MethodDefinition {
    std::string id;
    std::string name;
    /** Indices into DomainDefinition::constraints. */
    std::vector<int32_t> preconditions;
    std::vector<int32_t> invariants;
    /** Indices into DomainDefinition::primitives or ::compounds, in port order. */
    std::vector<TaskRef> subtasks;
};

/** Data of a compound task object (C# `new CompoundTask(...)` and its AddMethod calls). */
struct CompoundDefinition {
    std::string id;
    std::string name;
    bool is_behavior = false;
    /** Indices into DomainDefinition::methods, in port order (one method object may be attached twice). */
    std::vector<int32_t> methods;
};

/**
 * Everything `new Domain(id, name, compounds, constraints, effects)` receives in the C# core, with
 * object references as indices: identity is the index. Constraints and effect sets are made over
 * `symbols`.
 */
struct DomainDefinition {
    std::string id;
    std::string name;
    Symbols symbols;
    /** Constraint objects. */
    std::vector<Constraint> constraints;
    /** Effect set objects. */
    std::vector<EffectSet> effect_sets;
    /** The constraint library given to the domain (indices into constraints), in order. */
    std::vector<int32_t> constraint_library;
    /** The effect set library given to the domain (indices into effect_sets), in order. */
    std::vector<int32_t> effect_set_library;
    std::vector<PrimitiveDefinition> primitives;
    std::vector<MethodDefinition> methods;
    std::vector<CompoundDefinition> compounds;
    /** The declared compounds (indices into compounds), in order; a repeated one is kept once. */
    std::vector<int32_t> declared;
};

/** "Domain definition is invalid:" followed by one "\n- <problem>" per problem (C# DomainDefinitionException). */
HTN_CORE_API std::string format_problems(std::span<const std::string> problems);

/**
 * The immutable domain. Created whole by create() (or DomainBuilder::build); every accessor only
 * reads, so a domain may be shared by planners and states on any thread. It must outlive them.
 */
class HTN_CORE_API Domain {
public:
    Domain(const Domain&) = delete;
    Domain& operator=(const Domain&) = delete;
    ~Domain();

    /**
     * Builds a domain as the C# Domain constructor does (#11 rule 12). First the checks the C# objects
     * make when they are created, each failing alone: per primitive (ID, name, blank action ID), per
     * method (ID, name), per compound (ID, name, a method ID repeated in it); then the domain ID (one
     * segment) and name. Then discovery from the declared compounds, breadth-first over methods and
     * subtasks in port order, and every problem collected: duplicate compound, primitive and method
     * IDs, then two different constraints or effect sets under one name (library first, then method
     * preconditions and invariants, then primitive preconditions, or primitive effect sets). Ok, or
     * Definition with `problems` (C# texts, discovery order); an index out of range is Argument.
     */
    static Status create(DomainDefinition definition, std::unique_ptr<Domain>& out, std::vector<std::string>& problems);

    /** Stable domain ID (one segment). */
    const std::string& id() const { return id_; }

    /** Display name. */
    const std::string& name() const { return name_; }

    /** Key names and String literals; states of this domain read them. */
    const Symbols& symbols() const { return symbols_; }

    /** The constraint library: the given library plus every constraint used. */
    const ConstraintLibrary& constraints() const { return constraints_; }

    /** The effect set library: the given library plus every effect set used. */
    const EffectLibrary& effect_sets() const { return effect_sets_; }

    /** Every compound: declared ones first, then the ones reached through methods. */
    std::span<const CompoundTask> compounds() const { return compounds_; }

    /** Every primitive reached through methods, in discovery order. */
    std::span<const PrimitiveTask> primitives() const { return primitives_; }

    /** Every method, compound by compound in compound order, in port order. */
    std::span<const Method> methods() const { return methods_; }

    /** A valid compound, primitive or method index. */
    const CompoundTask& compound(int32_t index) const { return compounds_[static_cast<std::size_t>(index)]; }
    const PrimitiveTask& primitive(int32_t index) const { return primitives_[static_cast<std::size_t>(index)]; }
    const Method& method(int32_t index) const { return methods_[static_cast<std::size_t>(index)]; }

    /** True when `task` names a task of this domain. */
    bool is_task(TaskRef task) const;

    /** True when `index` names a method of this domain. */
    bool is_method(int32_t index) const { return index >= 0 && static_cast<std::size_t>(index) < methods_.size(); }

    /** Stable ID of a valid task. */
    const std::string& task_id(TaskRef task) const;

    /** The index of the compound, primitive or method with this ID (ordinal), or -1. */
    int32_t find_compound(std::string_view id) const;
    int32_t find_primitive(std::string_view id) const;
    int32_t find_method(std::string_view id) const;

    /**
     * As find_compound, find_primitive and find_method, or NotFound with the C# message
     * (`Domain '<domain>' has no compound '<id>'`; primitive, method).
     */
    Status get_compound(std::string_view id, int32_t& out, ErrorInfo& error) const;
    Status get_primitive(std::string_view id, int32_t& out, ErrorInfo& error) const;
    Status get_method(std::string_view id, int32_t& out, ErrorInfo& error) const;

    /** Whether every precondition of a primitive holds (C# ArePreconditionsSatisfied). */
    Status primitive_preconditions_satisfied(int32_t primitive, const WorldState& state, void* context, bool& satisfied,
                                             ErrorInfo& error) const;

    /** Applies every effect set of a primitive in order (C# ApplyPlanningEffects); not atomic. */
    Status apply_planning_effects(int32_t primitive, WorldState& state, void* context, ErrorInfo& error) const;

    /** Applies only the PlanAndExecute effect sets of a primitive, in order (C# ApplyExecutionEffects). */
    Status apply_execution_effects(int32_t primitive, WorldState& state, void* context, ErrorInfo& error) const;

    /** Whether a method's preconditions and then its invariants all hold (C# IsFeasible). */
    Status is_feasible(int32_t method, const WorldState& state, void* context, bool& feasible, ErrorInfo& error) const;

    /** Whether a method's invariants hold; true when it has none (C# AreInvariantsSatisfied). */
    Status are_invariants_satisfied(int32_t method, const WorldState& state, void* context, bool& satisfied,
                                    ErrorInfo& error) const;

    /**
     * Clears `out` and appends the feasible methods of a compound in port order (C#
     * CollectFeasibleMethods); allocates nothing once `out` has the capacity. Errors propagate.
     */
    Status collect_feasible_methods(int32_t compound, const WorldState& state, void* context, std::vector<int32_t>& out,
                                    ErrorInfo& error) const;

    /** "Domain(id)". */
    std::string to_string() const;

private:
    Domain();

    std::string id_;
    std::string name_;
    Symbols symbols_;
    ConstraintLibrary constraints_;
    EffectLibrary effect_sets_;
    std::vector<CompoundTask> compounds_;
    std::vector<PrimitiveTask> primitives_;
    std::vector<Method> methods_;
    std::unordered_map<std::string, int32_t> compounds_by_id_;
    std::unordered_map<std::string, int32_t> primitives_by_id_;
    std::unordered_map<std::string, int32_t> methods_by_id_;
};

}  // namespace htn
