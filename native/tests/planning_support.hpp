// Helpers shared by the planner, event, trace and cost tests: the small domains of the C# TestDomains
// and of the C# planner tests (key-door, backtracking, recursive loop, counter loop, empty method, roots),
// the stub strategies of StubStrategies.cs, and readers that turn planner output into IDs and text.
#pragma once

#include <cstdint>
#include <functional>
#include <memory>
#include <span>
#include <string>
#include <string_view>
#include <utility>
#include <vector>

#include "domain_support.hpp"
#include "htn/builder.hpp"
#include "htn/domain.hpp"
#include "htn/planner.hpp"
#include "htn/strategies.hpp"
#include "htn/world_state.hpp"

namespace htn_test {

/** A built domain and a state of it. */
struct PlanDomain {
    std::unique_ptr<htn::Domain> domain;
    std::unique_ptr<htn::WorldState> state;

    explicit PlanDomain(htn::DomainBuilder& builder)
        : domain(build(builder)), state(std::make_unique<htn::WorldState>(domain->symbols())) {}

    /** Writes a value at a key interned when building. */
    PlanDomain& set(std::string_view key, const htn::Value& value) {
        state->set(domain->symbols().keys.find(key), value);
        return *this;
    }

    /** The compound or primitive with this ID (compounds first). */
    htn::TaskRef task(std::string_view id) const {
        const int32_t compound = domain->find_compound(id);
        return compound >= 0 ? htn::TaskRef{htn::TaskKind::Compound, compound}
                             : htn::TaskRef{htn::TaskKind::Primitive, domain->find_primitive(id)};
    }

    /** A fresh state of the domain with the same values as `state`. */
    std::unique_ptr<htn::WorldState> copy() const {
        auto out = std::make_unique<htn::WorldState>(domain->symbols());
        out->assign(*state);
        return out;
    }
};

/** C# TestDomains.Is: the condition `key = value` as a named constraint of a method or primitive. */
template <typename Builder>
Builder& is(Builder& builder, htn::DomainBuilder& owner, std::string_view key, const htn::Value& value,
            std::string_view text) {
    const htn::KeyId id = owner.key(key);
    builder.condition(std::string(key) + " is " + std::string(text),
                      [id, value](htn::ConditionListBuilder& c) { c.is(id, value); });
    return builder;
}

/** C# TestDomains.Set: the plan-only effect `key = value` of a primitive. */
inline htn::PrimitiveBuilder& set(htn::PrimitiveBuilder& builder, htn::DomainBuilder& owner, std::string_view key,
                                  const htn::Value& value, std::string_view text,
                                  htn::EffectType type = htn::EffectType::PlanOnly) {
    const htn::KeyId id = owner.key(key);
    builder.effect("Set " + std::string(key) + " " + std::string(text), type,
                   [id, value](htn::EffectListBuilder& e) { e.set(id, value); });
    return builder;
}

/** The key-door domain of conformance case 1 (C# TestDomains.KeyDoor) with its state (C# KeyDoorState). */
inline PlanDomain key_door() {
    htn::DomainBuilder b("Key door", "key_door");
    b.key("has_key");
    b.key("door_open");
    b.key("at_goal");
    auto escape = b.compound("escape", "escape").method("escape.prepare_and_exit", "escape.prepare_and_exit");
    escape.call("ensure_has_key").call("ensure_door_open");
    auto goal = escape.action("go_to_goal", "go_to_goal");
    goal.do_action("test.go_to_goal");
    is(goal, b, "door_open", yes(), "True");
    set(goal, b, "at_goal", yes(), "True");
    auto key = b.compound("ensure_has_key", "ensure_has_key");
    auto already_key = key.method("ensure_has_key.already_has_key", "ensure_has_key.already_has_key");
    is(already_key, b, "has_key", yes(), "True");
    auto acquire = key.method("ensure_has_key.acquire_key", "ensure_has_key.acquire_key");
    is(acquire, b, "has_key", no(), "False");
    acquire.action("go_to_key", "go_to_key").do_action("test.go_to_key");
    auto pickup = acquire.action("pickup_key", "pickup_key");
    pickup.do_action("test.pickup_key");
    set(pickup, b, "has_key", yes(), "True");
    auto door = b.compound("ensure_door_open", "ensure_door_open");
    auto already_open = door.method("ensure_door_open.already_open", "ensure_door_open.already_open");
    is(already_open, b, "door_open", yes(), "True");
    auto open = door.method("ensure_door_open.open_door", "ensure_door_open.open_door");
    is(open, b, "door_open", no(), "False");
    open.action("go_to_door", "go_to_door").do_action("test.go_to_door");
    auto open_door = open.action("open_door", "open_door");
    open_door.do_action("test.open_door");
    is(open_door, b, "has_key", yes(), "True");
    set(open_door, b, "door_open", yes(), "True");
    PlanDomain d(b);
    d.set("has_key", no()).set("door_open", no()).set("at_goal", no());
    return d;
}

/** A compound "loop" whose only method is [step, loop] (C# TestDomains.Loop). */
inline PlanDomain loop() {
    htn::DomainBuilder b("Loop", "loop");
    b.compound("loop", "loop").method("loop.again", "loop.again").action("step", "step").end().call("loop");
    return PlanDomain(b);
}

/** Count while counter < 5, stop when it reaches 5 (C# TestDomains.CounterLoop), counter at 0. */
inline PlanDomain counter_loop() {
    htn::DomainBuilder b("Counter", "counter");
    const htn::KeyId counter = b.key("counter");
    auto count = b.compound("count", "count");
    count.method("count.stop", "count.stop").condition("Reached", [counter](htn::ConditionListBuilder& c) {
        c.greater_or_equal(counter, num(5));
    });
    auto again = count.method("count.again", "count.again");
    again.condition("Below", [counter](htn::ConditionListBuilder& c) { c.less(counter, num(5)); });
    again.action("step", "step").effect("Increment", htn::EffectType::PlanOnly, [counter](htn::EffectListBuilder& e) {
        e.add(counter, num(1));
    });
    again.call("count");
    PlanDomain d(b);
    d.set("counter", num(0));
    return d;
}

/** gather.water [water: fetch_water (wet), boil (has_pot)], gather.berries [pick_berries] (C# Backtracking). */
inline PlanDomain backtracking() {
    htn::DomainBuilder b("Test", "test");
    b.key("wet");
    b.key("has_pot");
    auto gather = b.compound("gather", "gather");
    gather.method("gather.water", "gather.water").call("water");
    gather.method("gather.berries", "gather.berries").action("pick_berries", "pick_berries");
    auto fetch = b.compound("water", "water").method("water.fetch", "water.fetch");
    auto fetch_water = fetch.action("fetch_water", "fetch_water");
    set(fetch_water, b, "wet", yes(), "True");
    auto boil = fetch.action("boil", "boil");
    is(boil, b, "has_pot", yes(), "True");
    return PlanDomain(b);
}

/** The gather compound of conformance case 9: water needs a bucket, berries, wood and stone are free. */
inline PlanDomain gather() {
    htn::DomainBuilder b("Test", "test");
    b.key("has_bucket");
    auto gather = b.compound("gather", "gather");
    auto water = gather.method("gather.water", "gather.water").action("use_bucket", "use_bucket");
    is(water, b, "has_bucket", yes(), "True");
    gather.method("gather.berries", "gather.berries").action("pick_berries", "pick_berries");
    gather.method("gather.wood", "gather.wood").action("chop", "chop");
    gather.method("gather.stone", "gather.stone").action("mine", "mine");
    return PlanDomain(b);
}

/** door.push [push (open)] (C# PlanningTraceTests.Blocked). */
inline PlanDomain blocked() {
    htn::DomainBuilder b("Test", "test");
    b.key("open");
    auto push = b.compound("door", "door").method("door.push", "door.push").action("push", "push");
    is(push, b, "open", yes(), "True");
    return PlanDomain(b);
}

/** r1.go [a], r2.go (open) [b], r3.go [c] (C# PlanThreeRoots), with `count` roots declared. */
inline PlanDomain three_roots(int count = 3) {
    htn::DomainBuilder b("Test", "test");
    b.key("open");
    b.compound("r1", "r1").method("r1.go", "r1.go").action("a", "a");
    auto r2 = b.compound("r2", "r2").method("r2.go", "r2.go");
    is(r2, b, "open", yes(), "True");
    r2.action("b", "b");
    if (count > 2) {
        b.compound("r3", "r3").method("r3.go", "r3.go").action("c", "c");
    }
    return PlanDomain(b);
}

/** done.nothing [] (an empty method). */
inline PlanDomain done() {
    htn::DomainBuilder b("Test", "test");
    b.compound("done", "done").method("done.nothing", "done.nothing");
    return PlanDomain(b);
}

/** One compound "pick" with methods pick.m0 ... pick.m(count-1), each calling one primitive (C# CompoundWithMethods).
 */
inline PlanDomain pick(int32_t count) {
    htn::DomainBuilder b("Test", "test");
    auto pick = b.compound("Pick", "pick");
    for (int32_t i = 0; i < count; ++i) {
        const std::string index = std::to_string(i);
        pick.method("M" + index, "pick.m" + index).action("Step " + index, "step" + index);
    }
    return PlanDomain(b);
}

/** The IDs of methods. */
inline std::vector<std::string> method_ids(const htn::Domain& domain, std::span<const int32_t> methods) {
    std::vector<std::string> out;
    for (const int32_t method : methods) {
        out.push_back(domain.method(method).id);
    }
    return out;
}

/** The IDs of the last plan's primitives. */
inline std::vector<std::string> task_ids(const htn::Domain& domain, const htn::Planner& planner) {
    std::vector<std::string> out;
    for (const int32_t task : planner.tasks()) {
        out.push_back(domain.primitive(task).id);
    }
    return out;
}

/** "method [start,end) depth d" (C# MethodDecomposition.ToString). */
inline std::string record_text(const htn::Domain& domain, const htn::Decomposition& record) {
    return domain.method(record.method).id + " [" + std::to_string(record.start) + "," + std::to_string(record.end)
           + ") depth " + std::to_string(record.depth);
}

/** The text of every record of the last plan. */
inline std::vector<std::string> record_texts(const htn::Domain& domain, std::span<const htn::Decomposition> records) {
    std::vector<std::string> out;
    for (const htn::Decomposition& record : records) {
        out.push_back(record_text(domain, record));
    }
    return out;
}

/** Returns the feasible methods in reverse order (C# ReverseStrategy). */
class ReverseStrategy final : public htn::MethodSelectionStrategy {
public:
    std::string_view name() const override { return "ReverseStrategy"; }

private:
    htn::Status order(const htn::Domain&, int32_t, std::span<const int32_t> feasible, int32_t, const htn::WorldState&,
                      void*, std::span<int32_t> out, htn::ErrorInfo&) override {
        for (std::size_t i = 0; i < feasible.size(); ++i) {
            out[i] = feasible[feasible.size() - 1 - i];
        }
        return htn::Status::Ok;
    }
};

/** Drops the first feasible method (C# DropFirstStrategy): a strategy written in an engine's language. */
class DropFirstStrategy final : public htn::CallbackStrategy {
public:
    DropFirstStrategy() : htn::CallbackStrategy("DropFirstStrategy") {}

private:
    int32_t order_external(const htn::Domain&, int32_t, std::span<const int32_t> feasible, int32_t,
                           const htn::WorldState&, void*, std::span<int32_t> out) override {
        if (feasible.empty()) {
            return 0;
        }
        for (std::size_t i = 1; i < feasible.size(); ++i) {
            out[i - 1] = feasible[i];
        }
        return static_cast<int32_t>(feasible.size()) - 1;
    }
};

/** Repeats the first feasible method in place of the second (C# DuplicateFirstStrategy); checked by the planner. */
class DuplicateFirstStrategy final : public htn::MethodSelectionStrategy {
public:
    std::string_view name() const override { return "DuplicateFirstStrategy"; }

private:
    htn::Status order(const htn::Domain&, int32_t, std::span<const int32_t> feasible, int32_t, const htn::WorldState&,
                      void*, std::span<int32_t> out, htn::ErrorInfo&) override {
        std::copy(feasible.begin(), feasible.end(), out.begin());
        if (out.size() > 1) {
            out[1] = out[0];
        }
        return htn::Status::Ok;
    }
};

/** One call a recording strategy received. */
struct StrategyCall {
    std::string task;
    std::vector<std::string> feasible;
    int32_t depth = 0;
};

/**
 * Records every call and keeps port order (C# RecordingStrategy); `on_call` runs on each call and may fail
 * it (its status is returned, with `code` in the error).
 */
class RecordingStrategy final : public htn::MethodSelectionStrategy {
public:
    std::vector<StrategyCall> calls;
    std::function<htn::Status()> on_call;

    std::string_view name() const override { return "RecordingStrategy"; }

private:
    htn::Status order(const htn::Domain& domain, int32_t compound, std::span<const int32_t> feasible, int32_t depth,
                      const htn::WorldState&, void*, std::span<int32_t> out, htn::ErrorInfo& error) override {
        calls.push_back(StrategyCall{domain.compound(compound).id, method_ids(domain, feasible), depth});
        if (on_call) {
            const htn::Status status = on_call();
            if (status != htn::Status::Ok) {
                error = htn::ErrorInfo{};
                error.code = status;
                return status;
            }
        }
        std::copy(feasible.begin(), feasible.end(), out.begin());
        return htn::Status::Ok;
    }
};

}  // namespace htn_test
