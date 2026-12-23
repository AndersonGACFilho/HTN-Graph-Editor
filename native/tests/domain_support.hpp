// Helpers shared by the domain, builder and validator tests: building with the fluent builder, a
// domain definition assembled like the C# object graph, and reading IDs back.
#pragma once

#include <algorithm>
#include <memory>
#include <optional>
#include <span>
#include <string>
#include <string_view>
#include <vector>

#include "htn/builder.hpp"
#include "htn/domain.hpp"
#include "htn/validation.hpp"

namespace htn_test {

/** Builds `builder`: the domain, or null (the failure in builder.error(), problems in builder.problems()). */
inline std::unique_ptr<htn::Domain> build(htn::DomainBuilder& builder) {
    std::unique_ptr<htn::Domain> domain;
    builder.build(domain);
    return domain;
}

/** True when building fails with Definition and `problem` among the problems. */
inline bool reports(htn::DomainBuilder& builder, std::string_view problem) {
    std::unique_ptr<htn::Domain> domain;
    if (builder.build(domain) != htn::Status::Definition) {
        return false;
    }
    const auto& problems = builder.problems();
    return std::find(problems.begin(), problems.end(), problem) != problems.end();
}

/** The IDs of a list of tasks. */
template <typename Task>
std::vector<std::string> ids(std::span<const Task> tasks) {
    std::vector<std::string> out;
    for (const Task& task : tasks) {
        out.push_back(task.id);
    }
    return out;
}

/** The IDs of the subtasks of a method. */
inline std::vector<std::string> subtask_ids(const htn::Domain& domain, std::string_view method_id) {
    std::vector<std::string> out;
    for (const htn::TaskRef& subtask : domain.method(domain.find_method(method_id)).subtasks) {
        out.push_back(domain.task_id(subtask));
    }
    return out;
}

/** The names of a domain's constraints in library order. */
inline std::vector<std::string> constraint_names(const htn::Domain& domain) {
    std::vector<std::string> out;
    for (htn::ConstraintId id = 0; id < domain.constraints().size(); ++id) {
        out.push_back(domain.constraints().at(id).name());
    }
    return out;
}

/** "Severity code elementId" of every issue, as the C# validator tests list them. */
inline std::vector<std::string> codes(const htn::ValidationReport& report) {
    std::vector<std::string> out;
    for (const htn::ValidationIssue& issue : report.issues()) {
        out.push_back(std::string(htn::to_string(issue.severity)) + " " + issue.code + " " + issue.element_id);
    }
    return out;
}

/** Validates with a catalog of `registered` action IDs. */
inline htn::ValidationReport validate(const htn::Domain& domain,
                                      std::initializer_list<std::string_view> registered = {}) {
    htn::ActionIdSet catalog;
    for (const std::string_view id : registered) {
        catalog.add(id);
    }
    return htn::DomainValidator(&catalog).validate(domain);
}

/** A data constraint over the builder's symbols (C# Constraint.Named). */
template <typename Define>
htn::Constraint named(htn::DomainBuilder& builder, std::string_view name, Define define) {
    htn::ConditionListBuilder conditions(builder.recorder().symbols());
    define(conditions);
    htn::Constraint made;
    htn::ErrorInfo error;
    htn::Constraint::make(name, conditions, made, error);
    return made;
}

/** A data effect set over the builder's symbols (C# EffectSet.Named). */
template <typename Define>
htn::EffectSet effects(htn::DomainBuilder& builder, std::string_view name, htn::EffectType type, Define define) {
    htn::EffectListBuilder list(builder.recorder().symbols());
    define(list);
    htn::EffectSet made;
    htn::ErrorInfo error;
    htn::EffectSet::make(name, static_cast<int32_t>(type), list, made, error);
    return made;
}

inline htn::Value yes() { return htn::Value::from_bool(true); }
inline htn::Value no() { return htn::Value::from_bool(false); }
inline htn::Value num(int64_t value) { return htn::Value::from_int(value); }

/** A domain definition assembled like the C# object graph: each call creates one object (its index). */
struct Graph {
    htn::DomainDefinition d;

    htn::KeyId key(std::string_view name) {
        htn::KeyId id = -1;
        d.symbols.keys.intern(name, id);
        return id;
    }

    int32_t constraint(htn::Constraint constraint) {
        d.constraints.push_back(std::move(constraint));
        return static_cast<int32_t>(d.constraints.size()) - 1;
    }

    /** A data constraint object (C# Constraint.Named); `define` receives the condition builder. */
    template <typename Define>
    int32_t named(std::string_view name, Define define) {
        htn::ConditionListBuilder builder(d.symbols);
        define(builder);
        htn::Constraint made;
        htn::ErrorInfo error;
        htn::Constraint::make(name, builder, made, error);
        return constraint(std::move(made));
    }

    int32_t effect_set(htn::EffectSet effect_set) {
        d.effect_sets.push_back(std::move(effect_set));
        return static_cast<int32_t>(d.effect_sets.size()) - 1;
    }

    /** A data effect set object (C# EffectSet.Named). */
    template <typename Define>
    int32_t effects(std::string_view name, htn::EffectType type, Define define) {
        htn::EffectListBuilder builder(d.symbols);
        define(builder);
        htn::EffectSet made;
        htn::ErrorInfo error;
        htn::EffectSet::make(name, static_cast<int32_t>(type), builder, made, error);
        return effect_set(std::move(made));
    }

    int32_t primitive(std::string id, std::string name, std::optional<std::string> action = std::nullopt,
                      std::vector<int32_t> preconditions = {}, std::vector<int32_t> effect_sets = {}) {
        d.primitives.push_back(htn::PrimitiveDefinition{std::move(id), std::move(name), std::move(action),
                                                        std::move(preconditions), std::move(effect_sets)});
        return static_cast<int32_t>(d.primitives.size()) - 1;
    }

    int32_t compound(std::string id, std::string name, bool is_behavior = false) {
        d.compounds.push_back(htn::CompoundDefinition{std::move(id), std::move(name), is_behavior, {}});
        return static_cast<int32_t>(d.compounds.size()) - 1;
    }

    int32_t method(std::string id, std::string name, std::vector<int32_t> preconditions = {},
                   std::vector<htn::TaskRef> subtasks = {}, std::vector<int32_t> invariants = {}) {
        d.methods.push_back(htn::MethodDefinition{std::move(id), std::move(name), std::move(preconditions),
                                                  std::move(invariants), std::move(subtasks)});
        return static_cast<int32_t>(d.methods.size()) - 1;
    }

    /** C# compound.AddMethod(method). */
    void attach(int32_t compound, int32_t method) {
        d.compounds[static_cast<std::size_t>(compound)].methods.push_back(method);
    }

    static htn::TaskRef p(int32_t primitive) { return htn::TaskRef{htn::TaskKind::Primitive, primitive}; }
    static htn::TaskRef c(int32_t compound) { return htn::TaskRef{htn::TaskKind::Compound, compound}; }

    /** C# `new Domain(id, name, declared, library)`: Ok, Definition (problems) or Argument. */
    htn::Status create(std::string id, std::string name, std::vector<int32_t> declared,
                       std::unique_ptr<htn::Domain>& out, std::vector<std::string>& problems,
                       std::vector<int32_t> library = {}) {
        d.id = std::move(id);
        d.name = std::move(name);
        d.declared = std::move(declared);
        d.constraint_library = std::move(library);
        return htn::Domain::create(std::move(d), out, problems);
    }

    /** As create, returning the domain or null. */
    std::unique_ptr<htn::Domain> domain(std::string id, std::string name, std::vector<int32_t> declared) {
        std::unique_ptr<htn::Domain> out;
        std::vector<std::string> problems;
        create(std::move(id), std::move(name), std::move(declared), out, problems);
        return out;
    }
};

}  // namespace htn_test
