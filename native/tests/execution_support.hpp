// Helpers shared by the executable plan and plan validator tests: the C# tests build free-standing
// primitive tasks and records over loose methods; the core needs them in a domain, so a test declares
// them here (each record's compound with its one method, every primitive under a holder compound) and
// reads back their indices.
#pragma once

#include <cstdint>
#include <memory>
#include <span>
#include <string>
#include <string_view>
#include <type_traits>
#include <utility>
#include <vector>

#include "htn/builder.hpp"
#include "htn/domain.hpp"
#include "htn/execution.hpp"
#include "htn/planner.hpp"
#include "htn/world_state.hpp"

namespace htn_test {

/** One condition `key = value`. */
struct Cond {
    std::string key;
    htn::Value value;
};

/** A named constraint of conditions (C# Constraint.Named). */
struct Requirement {
    std::string name;
    std::vector<Cond> conditions;
};

/** C# Requires(key, value), named needs (requires is a keyword): the constraint "<key> is <True|False|n>" with the one
 * condition `key = value`. */
inline Requirement needs(std::string key, const htn::Value& value) {
    std::string text;
    switch (value.kind()) {
        case htn::ValueKind::Bool: text = value.as_bool() ? "True" : "False"; break;
        default: text = std::to_string(value.as_int()); break;
    }
    std::string name = key + " is " + text;
    return Requirement{std::move(name), {Cond{std::move(key), value}}};
}

/** An effect set of one effect: `key = value` (C# Set), or `not key` when negate (C# the Flip set). */
struct Change {
    std::string name;
    std::string key;
    htn::Value value;
    htn::EffectType type = htn::EffectType::PlanOnly;
    bool negate = false;
};

/** C# Set(key, value, type): the effect set "Set <key>". */
inline Change set_to(std::string key, const htn::Value& value, htn::EffectType type = htn::EffectType::PlanOnly) {
    return Change{"Set " + key, std::move(key), value, type, false};
}

/** A primitive of a test: its ID, preconditions and effect sets. */
struct TaskSpec {
    std::string id;
    std::vector<Requirement> preconditions;
    std::vector<Change> effects;
};

/** A record of a test: compound and method name, span, depth, opened flag and the method's conditions. */
struct RecordSpec {
    std::string compound;
    std::string method;
    int32_t start = 0;
    int32_t end = 0;
    int32_t depth = 0;
    bool opened = false;
    std::vector<Requirement> preconditions;
    std::vector<Requirement> invariants;
};

/** A domain holding the tasks and records of a test, and their indices in it. */
struct ExecutionCase {
    std::unique_ptr<htn::Domain> domain;
    /** Primitive indices, in the order of the specs. */
    std::vector<int32_t> tasks;
    /** The records as the validator receives them. */
    std::vector<htn::RemainingDecomposition> records;
    /** The records as an executable plan receives them (candidates: the record's method). */
    std::vector<htn::MethodDecomposition> decompositions;

    /** A state of the domain with `entries` written in order. */
    std::unique_ptr<htn::WorldState> state(const std::vector<Cond>& entries = {}) const {
        auto out = std::make_unique<htn::WorldState>(domain->symbols());
        for (const Cond& entry : entries) {
            out->set(domain->symbols().keys.find(entry.key), entry.value);
        }
        return out;
    }

    /** A plan of the case's tasks and records at cursor 0. */
    htn::ExecutablePlan plan() const {
        htn::ExecutablePlan out;
        htn::ErrorInfo error;
        htn::ExecutablePlan::make(*domain, tasks, decompositions, out, error);
        return out;
    }

    /** The ID of a compound, or "-" for -1. */
    std::string compound_id(int32_t compound) const { return compound < 0 ? "-" : domain->compound(compound).id; }

    /** The ID of a method, or "-" for -1. */
    std::string method_id(int32_t method) const { return method < 0 ? "-" : domain->method(method).id; }

    /** The names of the keys. */
    std::vector<std::string> key_names(std::span<const htn::KeyId> keys) const {
        std::vector<std::string> out;
        for (const htn::KeyId key : keys) {
            out.emplace_back(domain->symbols().keys.text(key));
        }
        return out;
    }
};

namespace detail {

template <typename Builder>
void add_requirements(Builder& builder, htn::DomainBuilder& owner, const std::vector<Requirement>& requirements,
                      bool invariant = false) {
    for (const Requirement& requirement : requirements) {
        std::vector<std::pair<htn::KeyId, htn::Value>> conditions;
        for (const Cond& condition : requirement.conditions) {
            conditions.emplace_back(owner.key(condition.key), condition.value);
        }
        const auto define = [conditions](htn::ConditionListBuilder& c) {
            for (const auto& [key, value] : conditions) {
                c.is(key, value);
            }
        };
        if constexpr (std::is_same_v<Builder, htn::MethodBuilder>) {
            if (invariant) {
                builder.invariant(requirement.name, define);
                continue;
            }
        }
        builder.condition(requirement.name, define);
    }
}

}  // namespace detail

/**
 * Declares `tasks` under a holder compound and each record's compound with its one method (ID
 * "<compound>.<method>", no subtasks), interning `keys` too, and builds the domain.
 */
inline ExecutionCase execution_case(const std::vector<TaskSpec>& tasks, const std::vector<RecordSpec>& records = {},
                                    const std::vector<std::string>& keys = {}) {
    htn::DomainBuilder b("Test", "test");
    for (const std::string& key : keys) {
        b.key(key);
    }
    auto holder = b.compound("holder", "holder").method("holder.all", "holder.all");
    for (const TaskSpec& task : tasks) {
        auto primitive = holder.action(task.id, task.id);
        primitive.do_action("test." + task.id);
        detail::add_requirements(primitive, b, task.preconditions);
        for (const Change& change : task.effects) {
            const htn::KeyId key = b.key(change.key);
            const htn::Value value = change.value;
            const bool negate = change.negate;
            primitive.effect(change.name, change.type, [key, value, negate](htn::EffectListBuilder& e) {
                if (negate) {
                    e.negate(key);
                } else {
                    e.set(key, value);
                }
            });
        }
    }
    for (const RecordSpec& record : records) {
        auto method =
            b.compound(record.compound, record.compound).method(record.method, record.compound + "." + record.method);
        detail::add_requirements(method, b, record.preconditions);
        detail::add_requirements(method, b, record.invariants, true);
    }
    ExecutionCase out;
    b.build(out.domain);
    for (const TaskSpec& task : tasks) {
        out.tasks.push_back(out.domain->find_primitive(task.id));
    }
    for (const RecordSpec& record : records) {
        const int32_t method = out.domain->find_method(record.compound + "." + record.method);
        const int32_t compound = out.domain->find_compound(record.compound);
        out.records.push_back(
            htn::RemainingDecomposition{method, compound, record.start, record.end, record.depth, record.opened, -1});
        htn::MethodDecomposition decomposition;
        htn::ErrorInfo error;
        htn::MethodDecomposition::make(method, compound, record.start, record.end, record.depth, {method}, 0, false,
                                       decomposition, error);
        out.decompositions.push_back(std::move(decomposition));
    }
    return out;
}

}  // namespace htn_test
