// Helpers shared by the agent, shared fact, planning queue, authority, action and two-world tests (C#
// AgentTestKit, RecordingAction and SwitchableAuthority): small domains described like the C# task graphs
// and built with the fluent builder (every key a test writes is interned, because a native blackboard holds
// only the domain's keys), scripted engine actions logging "OnStart:walk", "Tick:walk", "OnEnd:walk:Success"
// and "OnAbort:walk" (a scripted status of kThrow makes the callback return a negative code, the counterpart
// of the C# action that throws), a counting validation through htn::AgentTestHooks, and the agent's events
// recorded as copies (results and violations are views valid until the next tick).
#pragma once

#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <memory>
#include <optional>
#include <span>
#include <string>
#include <string_view>
#include <unordered_map>
#include <unordered_set>
#include <utility>
#include <vector>

#include "domain_support.hpp"
#include "execution_support.hpp"
#include "htn/agent.hpp"
#include "htn/builder.hpp"
#include "htn/domain.hpp"
#include "htn/execution.hpp"
#include "htn/planner.hpp"
#include "htn/strategies.hpp"
#include "htn/world_state.hpp"
#include "test_framework.hpp"

namespace htn_test {

/** Scripted statuses (TaskStatus values; kThrow fails the callback, kUndefined is no TaskStatus). */
inline constexpr int32_t kRunning = 0;
inline constexpr int32_t kSuccess = 1;
inline constexpr int32_t kFailure = 2;
inline constexpr int32_t kThrow = -1;

/** A subtask: a primitive (declared at its first use, with its preconditions and effects) or a compound call. */
struct Sub {
    htn::TaskKind kind = htn::TaskKind::Primitive;
    std::string id;
    std::vector<Requirement> preconditions;
    std::vector<Change> effects;
};

/** C# AgentTestKit.Primitive: a primitive with action "test.<id>". */
inline Sub prim(std::string id, std::vector<Requirement> preconditions = {}, std::vector<Change> effects = {}) {
    return Sub{htn::TaskKind::Primitive, std::move(id), std::move(preconditions), std::move(effects)};
}

/** A call to a compound of the same domain. */
inline Sub call(std::string id) { return Sub{htn::TaskKind::Compound, std::move(id), {}, {}}; }

/** C# AgentTestKit.Method: a method with its ID, preconditions, invariants and ordered subtasks. */
struct MethodSpec {
    std::string id;
    std::vector<Requirement> preconditions;
    std::vector<Requirement> invariants;
    std::vector<Sub> subtasks;
};

/** A compound task and its methods in port order. */
struct CompoundSpec {
    std::string id;
    std::vector<MethodSpec> methods;
};

/** Patrol: [walk, look], no conditions. */
inline CompoundSpec patrol() {
    return CompoundSpec{"patrol", {MethodSpec{"patrol.loop", {}, {}, {prim("walk"), prim("look")}}}};
}

/** Enter: [walk, open_door], open_door requires door_locked false. */
inline CompoundSpec enter() {
    return CompoundSpec{
        "enter",
        {MethodSpec{"enter.walk_in", {}, {}, {prim("walk"), prim("open_door", {needs("door_locked", no())})}}}};
}

/** Conformance case 3: safe_route [take_detour, cross_detour] while dangerous, else [walk_direct]. */
inline CompoundSpec reach_exit() {
    const Requirement dangerous = needs("route_is_dangerous", yes());
    return CompoundSpec{
        "reach_exit",
        {MethodSpec{"reach_exit.safe_route", {dangerous}, {dangerous}, {prim("take_detour"), prim("cross_detour")}},
         MethodSpec{"reach_exit.direct", {needs("route_is_dangerous", no())}, {}, {prim("walk_direct")}}}};
}

/** Watch: calm [idle] while alarm_raised is false (precondition and invariant), alert [run] once true. */
inline CompoundSpec watch() {
    const Requirement calm = needs("alarm_raised", no());
    return CompoundSpec{"watch",
                        {MethodSpec{"watch.calm", {calm}, {calm}, {prim("idle")}},
                         MethodSpec{"watch.alert", {needs("alarm_raised", yes())}, {}, {prim("run")}}}};
}

/** A compound whose only method ("<id>.only") has the given subtasks. */
inline CompoundSpec sequence(const std::string& id, std::vector<Sub> subtasks = {}) {
    return CompoundSpec{id, {MethodSpec{id + ".only", {}, {}, std::move(subtasks)}}};
}

/** A compound whose only method requires a key that is never set. */
inline CompoundSpec impossible() {
    return CompoundSpec{"impossible", {MethodSpec{"impossible.never", {needs("never", yes())}, {}, {prim("walk")}}}};
}

/** Wander: left, right and stay, one method each (the seeded random strategy's choices). */
inline CompoundSpec wander() {
    return CompoundSpec{
        "wander",
        {MethodSpec{"wander.left", {}, {}, {prim("left")}}, MethodSpec{"wander.right", {}, {}, {prim("right")}},
         MethodSpec{"wander.stay", {}, {}, {prim("stay")}}}};
}

/** Every key the agent tests write, interned in each test domain. */
inline std::vector<std::string> standard_keys() {
    return {"noise", "alarm_raised", "door_open", "door_locked", "at_goal", "never", "has_key", "route_is_dangerous"};
}

/** Builds a domain declaring `compounds` (primitives under their first use) and interning `keys`. */
inline std::unique_ptr<htn::Domain> build_domain(const std::vector<CompoundSpec>& compounds,
                                                 const std::vector<std::string>& keys = standard_keys()) {
    htn::DomainBuilder b("Test", "test");
    for (const std::string& key : keys) {
        b.key(key);
    }
    std::unordered_set<std::string> declared;
    for (const CompoundSpec& compound : compounds) {
        auto compound_builder = b.compound(compound.id, compound.id);
        for (const MethodSpec& spec : compound.methods) {
            auto method = compound_builder.method(spec.id, spec.id);
            detail::add_requirements(method, b, spec.preconditions);
            detail::add_requirements(method, b, spec.invariants, true);
            for (const Sub& sub : spec.subtasks) {
                if (sub.kind == htn::TaskKind::Compound) {
                    method.call(sub.id);
                    continue;
                }
                if (!declared.insert(sub.id).second) {
                    method.use_primitive(sub.id);
                    continue;
                }
                auto primitive = method.action(sub.id, sub.id);
                primitive.do_action("test." + sub.id);
                detail::add_requirements(primitive, b, sub.preconditions);
                for (const Change& change : sub.effects) {
                    const htn::KeyId key = b.key(change.key);
                    const htn::Value value = change.value;
                    primitive.effect(change.name, change.type,
                                     [key, value](htn::EffectListBuilder& e) { e.set(key, value); });
                }
            }
        }
    }
    std::unique_ptr<htn::Domain> out;
    if (b.build(out) != htn::Status::Ok) {
        std::printf("  agent_support: the test domain does not build: %s\n", b.error().message.c_str());
        std::abort();
    }
    return out;
}

/** C# SwitchableAuthority: an authority callback whose answer the test sets. */
struct SwitchableAuthority {
    bool has_authority = true;

    static int32_t answer(void* user, void* /*context*/) {
        return static_cast<SwitchableAuthority*>(user)->has_authority ? 1 : 0;
    }

    htn::AuthorityCallback callback() { return htn::AuthorityCallback{&answer, this}; }
};

/** A queue clock advancing `milliseconds_per_call` on every read (C# SteppingClock), in 100 ns ticks. */
struct SteppingClock {
    double milliseconds_per_call = 0.0;
    int64_t calls = 0;

    static int64_t now(void* user) {
        auto& clock = *static_cast<SteppingClock*>(user);
        return static_cast<int64_t>(clock.milliseconds_per_call * 10000.0 * static_cast<double>(clock.calls++));
    }

    htn::QueueClock clock() { return htn::QueueClock{&now, this}; }
};

/** C# `new PlanningQueue(max, milliseconds, clock)`; aborts when the arguments are rejected. */
inline std::unique_ptr<htn::PlanningQueue> make_queue(int32_t max_plans = htn::PlanningQueue::kDefaultMaxPlansPerFrame,
                                                      double milliseconds = 0.0, htn::QueueClock clock = {}) {
    std::unique_ptr<htn::PlanningQueue> out;
    htn::ErrorInfo error;
    if (htn::PlanningQueue::make(max_plans, milliseconds, clock, out, error) != htn::Status::Ok) {
        std::printf("  agent_support: queue rejected: %s\n", error.message.c_str());
        std::abort();
    }
    return out;
}

/** Processes one frame of a queue and returns the plans built (C# ProcessFrame). */
inline int32_t process_frame(htn::PlanningQueue& queue) {
    int32_t built = 0;
    htn::ErrorInfo error;
    HTN_CHECK(queue.process_frame(built, error) == htn::Status::Ok);
    return built;
}

/** Raises a non-String fact on a channel (C# Raise(key, value)). */
inline htn::Status raise(htn::SharedFactChannel& channel, std::string_view key, const htn::Value& value) {
    htn::ErrorInfo error;
    return channel.raise(htn::SharedFact{key, value, {}}, nullptr, error);
}

/** Settings of a kit agent (C# HtnAgentOptions); the goal is built over the agent's domain. */
struct KitOptions {
    std::optional<Requirement> goal;
    int32_t stall_limit = htn::AgentOptions::kDefaultStallLimit;
    bool validate_only_when_changed = true;
    htn::PlanningQueue* planning_queue = nullptr;
    htn::AuthorityCallback authority;
};

/** A tick result copied out of the agent (C# AgentTickResult). */
struct RecordedTick {
    int64_t tick_index = 0;
    int32_t task = -1;
    std::optional<htn::TaskStatus> status;
    std::optional<htn::ReplanTrigger> trigger;
    std::vector<int32_t> planned_tasks;
    std::vector<int32_t> remaining_plan;
    std::optional<htn::PlanViolationKind> violation;
    int32_t aborted_task = -1;
    std::optional<htn::AgentStopReason> stop_reason;
    std::string message;
    bool waiting_for_planning = false;
    bool skipped_without_authority = false;
};

/** Copies a result (its plans and violation are views valid until the next tick). */
inline RecordedTick record(const htn::AgentTickResult& result) {
    RecordedTick out;
    out.tick_index = result.tick_index;
    out.task = result.task;
    if (result.has_status) {
        out.status = result.status;
    }
    if (result.replanned) {
        out.trigger = result.trigger;
    }
    const auto planned = result.planned_tasks();
    out.planned_tasks.assign(planned.begin(), planned.end());
    const auto remaining = result.remaining_plan();
    out.remaining_plan.assign(remaining.begin(), remaining.end());
    if (result.violation != nullptr) {
        out.violation = result.violation->violation().kind;
    }
    out.aborted_task = result.aborted_task;
    if (result.has_stop_reason) {
        out.stop_reason = result.stop_reason;
    }
    out.message = std::string(result.message);
    out.waiting_for_planning = result.waiting_for_planning;
    out.skipped_without_authority = result.skipped_without_authority;
    return out;
}

/** A plan change copied out of the handler (C# PlanChange; plans are shared values). */
struct RecordedChange {
    int64_t tick_index = 0;
    htn::ExecutablePlan previous_plan;
    htn::ExecutablePlan new_plan;
    htn::ReplanTrigger trigger = htn::ReplanTrigger::NoPlan;
    std::optional<htn::PlanViolationKind> violation;
    std::vector<htn::TaskRef> unplanned_roots;
};

/** "Running", "Success" or "Failure" (C# TaskStatus.ToString()). */
inline const char* status_name(htn::TaskStatus status) {
    switch (status) {
        case htn::TaskStatus::Running: return "Running";
        case htn::TaskStatus::Success: return "Success";
        case htn::TaskStatus::Failure: return "Failure";
    }
    return "?";
}

/**
 * Builds one agent over a small domain with scripted actions and records what it does (C# AgentTestKit).
 * Every primitive of the domain is registered as "test.<id>". Writes made with set() before the agent exists
 * are applied to its blackboard when it is created. Not copyable or movable (the callbacks refer to it).
 */
class AgentKit {
public:
    AgentKit() = default;
    AgentKit(const AgentKit&) = delete;
    AgentKit& operator=(const AgentKit&) = delete;

    /** ID of the agent. */
    std::string agent_id = "guard";
    /** Whether the actions write to log (off for the allocation cases). */
    bool log_calls = true;
    /** Whether the agent's events are recorded (off for the allocation cases). */
    bool record_events = true;

    /** Registry of the scripted actions. */
    htn::ActionRegistry registry;
    /** Lifecycle calls, for example "OnStart:walk", "Tick:walk", "OnEnd:walk:Success", "OnAbort:walk". */
    std::vector<std::string> log;
    /** Rent and Return calls (the engine-side instance pool). */
    int32_t rents = 0;
    int32_t returns = 0;
    /** Number of validations the agent ran. */
    int32_t validations = 0;
    /** Tick results raised by ticked. */
    std::vector<RecordedTick> ticks;
    /** Plan changes raised by plan_changed. */
    std::vector<RecordedChange> changes;
    /** Stop reasons raised by stopped. */
    std::vector<htn::AgentStopReason> stops;
    /** Copies of the snapshots raised by blackboard_changed. */
    std::vector<std::unique_ptr<htn::WorldState>> snapshots;
    /** Status and details of the last tick(). */
    htn::Status status = htn::Status::Ok;
    htn::ErrorInfo error;

    /** Scripts the statuses an action returns on successive ticks; afterwards it returns Success. */
    void script(std::string_view primitive, std::vector<int32_t> statuses) {
        scripts_[action_id(primitive)] = Script{std::move(statuses), 0};
    }

    /** Makes the action's start call fail (C# RecordingAction.ThrowOnStart). */
    void throw_on_start(std::string_view primitive) { throw_on_start_.insert(action_id(primitive)); }

    /** Writes the blackboard now, or when the agent is created. */
    void set(std::string_view key, const htn::Value& value) {
        if (!blackboard_) {
            pending_.emplace_back(std::string(key), value);
            return;
        }
        blackboard_->set(key_id(key), value);
    }

    /** Whether the blackboard holds `key`. */
    bool has(std::string_view key) const { return blackboard_->has(key_id(key)); }

    /** The value at `key` (the default value when absent). */
    htn::Value get(std::string_view key) const {
        htn::Value out;
        blackboard_->try_get(key_id(key), out);
        return out;
    }

    /** Builds an agent planning `roots` (each a compound of its own domain) depth-first or with `strategy`. */
    htn::Agent& agent(const std::vector<CompoundSpec>& roots, const KitOptions& options = {},
                      htn::MethodSelectionStrategy* strategy = nullptr) {
        owned_domain_ = build_domain(roots);
        std::vector<std::string> ids;
        for (const CompoundSpec& root : roots) {
            ids.push_back(root.id);
        }
        return agent_over(*owned_domain_, ids, options, strategy);
    }

    /** Builds an agent over a given, possibly shared, domain. */
    htn::Agent& agent_over(const htn::Domain& domain, const std::vector<std::string>& roots,
                           const KitOptions& options = {}, htn::MethodSelectionStrategy* strategy = nullptr) {
        domain_ = &domain;
        for (const htn::PrimitiveTask& primitive : domain.primitives()) {
            int32_t index = -1;
            htn::ErrorInfo ignored;
            if (primitive.has_action && registry.find(primitive.action_id) < 0) {
                registry.add(primitive.action_id, htn::ActionCallback{&act, this}, index, ignored);
            }
        }
        planner_ = std::make_unique<htn::Planner>(domain, strategy);
        blackboard_ = std::make_unique<htn::WorldState>(domain.symbols());
        for (const auto& [key, value] : pending_) {
            blackboard_->set(key_id(key), value);
        }
        pending_.clear();
        std::vector<htn::TaskRef> refs;
        for (const std::string& id : roots) {
            refs.push_back(root(id));
        }
        htn::AgentOptions agent_options;
        if (options.goal.has_value()) {
            htn::ConditionListBuilder conditions(domain.symbols());
            for (const Cond& condition : options.goal->conditions) {
                conditions.is(key_id(condition.key), condition.value);
            }
            htn::Constraint goal;
            htn::ErrorInfo ignored;
            htn::Constraint::make(options.goal->name, conditions, goal, ignored);
            agent_options.goal = std::move(goal);
        }
        agent_options.stall_limit = options.stall_limit;
        agent_options.validate_only_when_changed = options.validate_only_when_changed;
        agent_options.planning_queue = options.planning_queue;
        agent_options.authority = options.authority;
        htn::ErrorInfo failure;
        if (htn::Agent::create(agent_id, *planner_, registry, *blackboard_, refs, std::move(agent_options), this,
                               agent_, failure, {}, htn::AgentTestHooks{&validate, this})
            != htn::Status::Ok) {
            std::printf("  agent_support: agent not created: %s\n", failure.message.c_str());
            std::abort();
        }
        if (record_events) {
            subscribe();
        }
        return *agent_;
    }

    /** The agent. */
    htn::Agent& agent() { return *agent_; }

    /** Ticks the agent, keeping the status in `status` and `error`, and returns its result. */
    const htn::AgentTickResult& tick() {
        status = agent_->tick(error);
        return agent_->last_result();
    }

    /** Ticks the agent `count` times and returns the last result (C# TickTimes). */
    const htn::AgentTickResult& tick_times(int32_t count) {
        for (int32_t i = 0; i < count; ++i) {
            tick();
        }
        return agent_->last_result();
    }

    /** The agent's domain. */
    const htn::Domain& domain() const { return *domain_; }

    /** The blackboard (exists once the agent was created). */
    htn::WorldState& blackboard() { return *blackboard_; }

    /** The planner. */
    htn::Planner& planner() { return *planner_; }

    /** The compound with this ID. */
    htn::TaskRef root(std::string_view id) const {
        return htn::TaskRef{htn::TaskKind::Compound, domain_->find_compound(id)};
    }

    /** The ID of a primitive, or "" for -1 (C# null). */
    std::string id(int32_t task) const { return task < 0 ? std::string() : domain_->primitive(task).id; }

    /** The IDs of primitives. */
    std::vector<std::string> ids(std::span<const int32_t> tasks) const {
        std::vector<std::string> out;
        for (const int32_t task : tasks) {
            out.push_back(id(task));
        }
        return out;
    }

    /** Number of log entries equal to `call`. */
    int32_t count(std::string_view call) const {
        int32_t n = 0;
        for (const std::string& entry : log) {
            n += entry == call ? 1 : 0;
        }
        return n;
    }

    /** Whether the log holds `call`. */
    bool logged(std::string_view call) const { return count(call) > 0; }

private:
    struct Script {
        std::vector<int32_t> statuses;
        std::size_t next = 0;
    };

    static std::string action_id(std::string_view primitive) { return "test." + std::string(primitive); }

    htn::KeyId key_id(std::string_view key) const {
        const htn::KeyId id = domain_->symbols().keys.find(key);
        if (id < 0) {
            std::printf("  agent_support: key '%.*s' is not interned in the test domain\n",
                        static_cast<int>(key.size()), key.data());
            std::abort();
        }
        return id;
    }

    void note(std::string_view call, std::string_view name, std::string_view suffix = {}) {
        if (!log_calls) {
            return;
        }
        std::string entry(call);
        entry.append(name);
        if (!suffix.empty()) {
            entry.append(":").append(suffix);
        }
        log.push_back(std::move(entry));
    }

    int32_t next(const std::string& action) {
        const auto found = scripts_.find(action);
        if (found == scripts_.end() || found->second.next >= found->second.statuses.size()) {
            return kSuccess;
        }
        return found->second.statuses[found->second.next++];
    }

    static int32_t act(const htn::ActionCall& call, void* user, void* /*context*/, int32_t* out_status) {
        AgentKit& kit = *static_cast<AgentKit*>(user);
        const std::string& action = kit.registry.id(call.action);
        const std::string_view name = std::string_view(action).substr(5);
        switch (call.phase) {
            case htn::ActionPhase::Rent: ++kit.rents; return 0;
            case htn::ActionPhase::Start:
                kit.note("OnStart:", name);
                return kit.throw_on_start_.count(action) != 0 ? kThrow : 0;
            case htn::ActionPhase::Tick: {
                kit.note("Tick:", name);
                const int32_t scripted = kit.next(action);
                if (scripted == kThrow) {
                    return kThrow;
                }
                *out_status = scripted;
                return 0;
            }
            case htn::ActionPhase::End: kit.note("OnEnd:", name, status_name(call.status)); return 0;
            case htn::ActionPhase::Abort: kit.note("OnAbort:", name); return 0;
            case htn::ActionPhase::Return: ++kit.returns; return 0;
        }
        return 0;
    }

    static htn::Status validate(const htn::ExecutablePlan& plan, const htn::WorldState& state, void* context,
                                htn::PlanValidation& out, htn::ErrorInfo& error, void* user) {
        AgentKit& kit = *static_cast<AgentKit*>(user);
        ++kit.validations;
        return kit.validator_.validate(plan, state, context, out, error);
    }

    void subscribe() {
        subscriptions_.add(
            agent_->ticked().subscribe([this](const htn::AgentTickResult& r) { ticks.push_back(record(r)); }));
        subscriptions_.add(agent_->plan_changed().subscribe([this](const htn::PlanChange& change) {
            RecordedChange copy;
            copy.tick_index = change.tick_index;
            copy.previous_plan = change.previous_plan;
            copy.new_plan = change.new_plan;
            copy.trigger = change.trigger;
            if (change.violation != nullptr) {
                copy.violation = change.violation->violation().kind;
            }
            copy.unplanned_roots.assign(change.unplanned_roots.begin(), change.unplanned_roots.end());
            changes.push_back(std::move(copy));
        }));
        subscriptions_.add(
            agent_->stopped().subscribe([this](const htn::AgentStopReason& reason) { stops.push_back(reason); }));
        subscriptions_.add(agent_->blackboard_changed().subscribe([this](const htn::WorldState& snapshot) {
            auto copy = std::make_unique<htn::WorldState>(snapshot.symbols());
            copy->assign(snapshot);
            snapshots.push_back(std::move(copy));
        }));
    }

    std::unique_ptr<htn::Domain> owned_domain_;
    const htn::Domain* domain_ = nullptr;
    htn::PlanValidator validator_;
    std::unordered_map<std::string, Script> scripts_;
    std::unordered_set<std::string> throw_on_start_;
    std::vector<std::pair<std::string, htn::Value>> pending_;
    std::unique_ptr<htn::Planner> planner_;
    std::unique_ptr<htn::WorldState> blackboard_;
    htn::EventSubscriptionSet subscriptions_;
    std::unique_ptr<htn::Agent> agent_;
};

}  // namespace htn_test
