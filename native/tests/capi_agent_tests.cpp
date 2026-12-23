// Agents, actions, shared fact channels and planning queues of ABI 8 through the C ABI: registration errors,
// creation errors with the core message, the case 3 flow with its action calls, tick results and events, the
// violation read through the htn_validation functions, channels writing blackboards, queue budgets with an
// injected clock, authority by value and by callback, callback failures, and allocation of an idle tick.
#include <cstring>
#include <string>
#include <vector>

#include "allocation_counter.hpp"
#include "htn/htn.h"
#include "test_framework.hpp"

namespace {

htn_value boolean(bool value) {
    htn_value out{};
    out.kind = HTN_KIND_BOOL;
    out.u.i = value ? 1 : 0;
    return out;
}

// What the scripted actions saw: one entry per call ("Rent:take_detour", "Tick:take_detour", ...).
struct ActionLog {
    std::vector<std::string> calls;
    std::vector<int32_t> script;
    bool fail_next_start = false;
    bool quiet = false;
    int32_t undefined_status = -1;
};

const char* phase_name(int32_t phase) {
    switch (phase) {
        case HTN_ACTION_RENT: return "Rent";
        case HTN_ACTION_START: return "Start";
        case HTN_ACTION_TICK: return "Tick";
        case HTN_ACTION_END: return "End";
        case HTN_ACTION_ABORT: return "Abort";
        default: return "Return";
    }
}

// The action of every primitive: logs the call, returns the next scripted status (Running when none is left).
int32_t scripted(const htn_action_call* call, void* user, void* context, int32_t* out_status) {
    auto* log = static_cast<ActionLog*>(context);
    if (!log->quiet) {
        log->calls.push_back(std::string(phase_name(call->phase)) + ":" + static_cast<const char*>(user));
    }
    if (call->phase == HTN_ACTION_START && log->fail_next_start) {
        log->fail_next_start = false;
        return -7;
    }
    if (call->phase == HTN_ACTION_TICK) {
        if (log->undefined_status >= 0) {
            *out_status = log->undefined_status;
            return 0;
        }
        if (log->script.empty()) {
            *out_status = HTN_STATUS_RUNNING;
        } else {
            *out_status = log->script.front();
            log->script.erase(log->script.begin());
        }
    }
    return 0;
}

// Conformance case 3: reach_exit.safe_route (precondition and invariant route_is_dangerous = true)
// [take_detour, cross_detour], reach_exit.direct (route_is_dangerous = false) [walk_direct]; at_exit set by
// walk_direct at execution.
struct CaseThree {
    htn_domain* domain = nullptr;
    htn_state* blackboard = nullptr;
    htn_planner* planner = nullptr;
    htn_actions* actions = nullptr;
    int32_t dangerous = -1;
    int32_t at_exit = -1;
    int32_t reach_exit = -1;
    int32_t take_detour = -1;
    int32_t walk_direct = -1;

    explicit CaseThree(bool register_all = true) {
        htn_builder* builder = htn_builder_create("Test", "test");
        htn_builder_intern_key(builder, "route_is_dangerous", &dangerous);
        htn_builder_intern_key(builder, "at_exit", &at_exit);
        htn_condition condition{};
        condition.key = dangerous;
        condition.op = HTN_COND_EQUAL;
        condition.expected = boolean(true);
        int32_t is_dangerous = -1;
        htn_builder_new_constraint(builder, "route_is_dangerous is True", &condition, 1, &is_dangerous);
        condition.expected = boolean(false);
        int32_t is_safe = -1;
        htn_builder_new_constraint(builder, "route_is_dangerous is False", &condition, 1, &is_safe);
        htn_effect effect{};
        effect.key = at_exit;
        effect.op = HTN_EFFECT_SET;
        effect.operand = boolean(true);
        int32_t exit = -1;
        htn_builder_new_effect_set(builder, "Set at_exit", HTN_EFFECT_TYPE_PLAN_AND_EXECUTE, &effect, 1, &exit);
        int32_t compound = -1;
        int32_t method = -1;
        int32_t primitive = -1;
        htn_builder_compound(builder, "reach_exit", "reach_exit", &compound);
        htn_builder_method(builder, compound, "safe_route", "reach_exit.safe_route", &method);
        htn_builder_condition(builder, method, is_dangerous);
        htn_builder_invariant(builder, method, is_dangerous);
        htn_builder_action(builder, method, "take_detour", "take_detour", &primitive);
        htn_builder_do(builder, primitive, "test.take_detour");
        htn_builder_action(builder, method, "cross_detour", "cross_detour", &primitive);
        htn_builder_do(builder, primitive, "test.cross_detour");
        htn_builder_method(builder, compound, "direct", "reach_exit.direct", &method);
        htn_builder_condition(builder, method, is_safe);
        htn_builder_action(builder, method, "walk_direct", "walk_direct", &primitive);
        htn_builder_do(builder, primitive, "test.walk_direct");
        htn_builder_effect(builder, primitive, exit);
        htn_builder_build(builder, &domain);
        htn_builder_destroy(builder);
        htn_domain_find_compound(domain, "reach_exit", &reach_exit);
        htn_domain_find_primitive(domain, "take_detour", &take_detour);
        htn_domain_find_primitive(domain, "walk_direct", &walk_direct);
        blackboard = htn_state_create(domain);
        set(dangerous, true);
        set(at_exit, false);
        planner = htn_planner_create(domain, nullptr, 64);
        actions = htn_actions_create();
        int32_t index = -1;
        htn_actions_add(actions, "test.take_detour", &scripted, const_cast<char*>("take_detour"), &index);
        htn_actions_add(actions, "test.walk_direct", &scripted, const_cast<char*>("walk_direct"), &index);
        if (register_all) {
            htn_actions_add(actions, "test.cross_detour", &scripted, const_cast<char*>("cross_detour"), &index);
        }
    }

    CaseThree(const CaseThree&) = delete;
    CaseThree& operator=(const CaseThree&) = delete;

    ~CaseThree() {
        htn_actions_destroy(actions);
        htn_planner_destroy(planner);
        htn_state_destroy(blackboard);
        htn_domain_destroy(domain);
    }

    void set(int32_t key, bool value) const {
        const htn_value written = boolean(value);
        htn_state_set(blackboard, key, &written);
    }

    htn_agent_options options() const {
        htn_agent_options out{};
        out.stall_limit = 5;
        out.validate_only_when_changed = 1;
        return out;
    }

    htn_agent* agent(ActionLog& log, const htn_agent_options& with) const {
        const htn_task_ref root{HTN_TASK_COMPOUND, reach_exit};
        htn_agent* out = nullptr;
        htn_agent_create("guard", planner, actions, blackboard, &root, 1, &with, &log, &out, nullptr, nullptr, 0,
                         nullptr);
        return out;
    }
};

// Records agent events by kind, with the tick result's trigger and the plan change's previous task count.
struct EventLog {
    std::vector<std::string> events;
};

int32_t record_event(int32_t kind, const void* payload, void* user, void*) {
    auto* log = static_cast<EventLog*>(user);
    switch (kind) {
        case HTN_AGENT_EVENT_TICKED: {
            const auto* result = static_cast<const htn_tick_result*>(payload);
            log->events.push_back("Ticked:" + std::to_string(result->tick_index) + ":"
                                  + std::to_string(result->trigger));
            break;
        }
        case HTN_AGENT_EVENT_PLAN_CHANGED: {
            const auto* change = static_cast<const htn_plan_change*>(payload);
            htn_plan_cursor previous{};
            htn_executable_plan_cursor(change->previous_plan, &previous);
            log->events.push_back("PlanChanged:" + std::to_string(change->trigger) + ":"
                                  + std::to_string(previous.task_count) + ":"
                                  + (change->violation != nullptr ? "violation" : "none"));
            break;
        }
        case HTN_AGENT_EVENT_STOPPED:
            log->events.push_back("Stopped:" + std::to_string(*static_cast<const int32_t*>(payload)));
            break;
        default: log->events.push_back("BlackboardChanged"); break;
    }
    return 0;
}

int32_t failing_event(int32_t, const void*, void*, void*) { return -3; }

int32_t no_authority(void*, void*) { return 0; }

int64_t fake_clock(void* user) { return *static_cast<int64_t*>(user); }

int32_t goal_at_exit(const htn_state* state, void* user, void*) {
    htn_value value{};
    const int32_t key = *static_cast<int32_t*>(user);
    return htn_state_get(state, key, &value) == 1 && value.kind == HTN_KIND_BOOL && value.u.i == 1 ? 1 : 0;
}

}  // namespace

HTN_TEST(Capi_ActionsAdd_MalformedId_ReturnsArgumentWithCoreMessage) {
    htn_actions* actions = htn_actions_create();
    int32_t index = -1;
    HTN_CHECK(htn_actions_add(actions, "walk", &scripted, nullptr, &index) == HTN_ERR_ARGUMENT);
    htn_error error{};
    htn_actions_last_error(actions, &error);
    HTN_CHECK(error.argument == HTN_ARG_ACTION_ID);
    char message[256];
    int32_t length = 0;
    htn_actions_last_error_message(actions, message, sizeof message, &length);
    HTN_CHECK(std::string(message) == "Action id 'walk' must match ^[a-z][a-z0-9_]*(\\.[a-z][a-z0-9_]*)+$.");
    htn_actions_destroy(actions);
}

HTN_TEST(Capi_ActionsAdd_RepeatedId_ReturnsInvalidOperation) {
    htn_actions* actions = htn_actions_create();
    int32_t index = -1;
    htn_actions_add(actions, "test.walk", &scripted, nullptr, &index);
    HTN_CHECK(htn_actions_add(actions, "test.walk", &scripted, nullptr, &index) == HTN_ERR_INVALID_OPERATION);
    HTN_CHECK(htn_actions_count(actions) == 1);
    HTN_CHECK(htn_actions_find(actions, "test.walk") == 0);
    HTN_CHECK(htn_actions_find(actions, "test.run") == -1);
    htn_actions_destroy(actions);
}

HTN_TEST(Capi_AgentCreate_UnregisteredAction_WritesCoreMessage) {
    CaseThree fixture(false);
    ActionLog log;
    const htn_agent_options options = fixture.options();
    const htn_task_ref root{HTN_TASK_COMPOUND, fixture.reach_exit};
    htn_agent* agent = nullptr;
    htn_error error{};
    char message[256];
    int32_t length = 0;
    const int32_t status = htn_agent_create("guard", fixture.planner, fixture.actions, fixture.blackboard, &root, 1,
                                            &options, &log, &agent, &error, message, sizeof message, &length);
    HTN_CHECK(status == HTN_ERR_INVALID_OPERATION);
    HTN_CHECK(agent == nullptr);
    HTN_CHECK(std::string(message)
              == "Primitive tasks [cross_detour] have no action or use action ids that are not registered: "
                 "[test.cross_detour].");
}

HTN_TEST(Capi_AgentCreate_ZeroStallLimit_ReturnsArgument) {
    CaseThree fixture;
    ActionLog log;
    htn_agent_options options = fixture.options();
    options.stall_limit = 0;
    const htn_task_ref root{HTN_TASK_COMPOUND, fixture.reach_exit};
    htn_agent* agent = nullptr;
    htn_error error{};
    char message[128];
    int32_t length = 0;
    HTN_CHECK(htn_agent_create("guard", fixture.planner, fixture.actions, fixture.blackboard, &root, 1, &options, &log,
                               &agent, &error, message, sizeof message, &length)
              == HTN_ERR_ARGUMENT);
    HTN_CHECK(error.argument == HTN_ARG_STALL_LIMIT);
    HTN_CHECK(std::string(message) == "Stall limit must be at least 1, got 0.");
}

HTN_TEST(Capi_AgentTick_CaseThree_ReplansOnUnjustifiedMethodAndAbortsTheDetour) {
    CaseThree fixture;
    ActionLog log;
    log.script = {HTN_STATUS_RUNNING, HTN_STATUS_SUCCESS};
    htn_agent* agent = fixture.agent(log, fixture.options());
    HTN_CHECK(htn_agent_tick(agent) == HTN_OK);
    htn_tick_result first{};
    htn_agent_result(agent, &first);
    HTN_CHECK(first.trigger == HTN_TRIGGER_NO_PLAN);
    HTN_CHECK(first.task == fixture.take_detour);
    HTN_CHECK(first.status == HTN_STATUS_RUNNING);
    HTN_CHECK(first.planned_count == 2);
    fixture.set(fixture.dangerous, false);
    HTN_CHECK(htn_agent_tick(agent) == HTN_OK);
    htn_tick_result second{};
    htn_agent_result(agent, &second);
    HTN_CHECK(second.trigger == HTN_TRIGGER_UNJUSTIFIED_METHOD);
    HTN_CHECK(second.aborted_task == fixture.take_detour);
    HTN_CHECK(second.task == fixture.walk_direct);
    HTN_CHECK(second.status == HTN_STATUS_SUCCESS);
    HTN_CHECK(second.remaining_count == 0);
    htn_violation violation{};
    HTN_CHECK(htn_validation_violation(second.violation, &violation) == 1);
    HTN_CHECK(violation.kind == HTN_VIOLATION_UNJUSTIFIED_METHOD);
    HTN_CHECK(violation.key_count == 1);
    const std::vector<std::string> expected{
        "Rent:take_detour", "Start:take_detour", "Tick:take_detour", "Abort:take_detour", "Return:take_detour",
        "Rent:walk_direct", "Start:walk_direct", "Tick:walk_direct", "End:walk_direct",   "Return:walk_direct"};
    HTN_CHECK(log.calls == expected);
    htn_value at_exit{};
    htn_state_get(fixture.blackboard, fixture.at_exit, &at_exit);
    HTN_CHECK(at_exit.u.i == 1);
    htn_agent_destroy(agent);
}

HTN_TEST(Capi_AgentSubscribe_CaseThree_RaisesEventsInOrder) {
    CaseThree fixture;
    ActionLog log;
    log.script = {HTN_STATUS_RUNNING, HTN_STATUS_SUCCESS};
    htn_agent_options options = fixture.options();
    options.goal = &goal_at_exit;
    options.goal_user = &fixture.at_exit;
    htn_agent* agent = fixture.agent(log, options);
    EventLog events;
    int64_t id = 0;
    for (int32_t kind = HTN_AGENT_EVENT_TICKED; kind <= HTN_AGENT_EVENT_BLACKBOARD_CHANGED; ++kind) {
        HTN_CHECK(htn_agent_subscribe(agent, kind, &record_event, &events, &id) == HTN_OK);
    }
    htn_agent_tick(agent);
    fixture.set(fixture.dangerous, false);
    htn_agent_tick(agent);
    htn_agent_tick(agent);
    const std::vector<std::string> expected{
        "BlackboardChanged", "PlanChanged:0:0:none", "Ticked:1:0",  "BlackboardChanged", "PlanChanged:4:2:violation",
        "Ticked:2:4",        "BlackboardChanged",    "Ticked:3:-1", "Stopped:0"};
    HTN_CHECK(events.events == expected);
    htn_tick_result last{};
    htn_agent_result(agent, &last);
    HTN_CHECK(std::string(last.message, static_cast<std::size_t>(last.message_length)) == "Goal reached.");
    htn_agent_info info{};
    htn_agent_get_info(agent, &info);
    HTN_CHECK(info.stop_reason == HTN_STOP_GOAL_REACHED);
    HTN_CHECK(info.tick_count == 3);
    htn_agent_destroy(agent);
}

HTN_TEST(Capi_AgentSubscribe_HandlerFails_TickReturnsCallback) {
    CaseThree fixture;
    ActionLog log;
    htn_agent* agent = fixture.agent(log, fixture.options());
    int64_t id = 0;
    htn_agent_subscribe(agent, HTN_AGENT_EVENT_TICKED, &failing_event, nullptr, &id);
    HTN_CHECK(htn_agent_tick(agent) == HTN_ERR_CALLBACK);
    htn_error error{};
    htn_agent_last_error(agent, &error);
    HTN_CHECK(error.a == -3);
    htn_agent_unsubscribe(agent, id);
    HTN_CHECK(htn_agent_tick(agent) == HTN_OK);
    htn_agent_destroy(agent);
}

HTN_TEST(Capi_AgentTick_ActionFails_ReturnsCallbackAndKeepsTheExecution) {
    CaseThree fixture;
    ActionLog log;
    log.fail_next_start = true;
    htn_agent* agent = fixture.agent(log, fixture.options());
    HTN_CHECK(htn_agent_tick(agent) == HTN_ERR_CALLBACK);
    htn_agent_info info{};
    htn_agent_get_info(agent, &info);
    HTN_CHECK(info.execution_task == fixture.take_detour);
    HTN_CHECK(info.execution_state == HTN_EXECUTION_NOT_STARTED);
    HTN_CHECK(htn_agent_tick(agent) == HTN_OK);
    htn_agent_get_info(agent, &info);
    HTN_CHECK(info.execution_state == HTN_EXECUTION_RUNNING);
    htn_agent_destroy(agent);
}

HTN_TEST(Capi_AgentTick_UndefinedStatus_ReturnsInvalidOperationWithMessage) {
    CaseThree fixture;
    ActionLog log;
    log.undefined_status = 9;
    htn_agent* agent = fixture.agent(log, fixture.options());
    HTN_CHECK(htn_agent_tick(agent) == HTN_ERR_INVALID_OPERATION);
    char message[128];
    int32_t length = 0;
    htn_agent_last_error_message(agent, message, sizeof message, &length);
    HTN_CHECK(std::string(message) == "Action 'test.take_detour' returned undefined status 9.");
    htn_agent_destroy(agent);
}

HTN_TEST(Capi_AgentSetAuthority_False_SkipsAndAbortsTheRunningAction) {
    CaseThree fixture;
    ActionLog log;
    htn_agent* agent = fixture.agent(log, fixture.options());
    htn_agent_tick(agent);
    htn_agent_set_authority(agent, 0);
    htn_agent_tick(agent);
    htn_tick_result result{};
    htn_agent_result(agent, &result);
    HTN_CHECK(result.skipped_without_authority == 1);
    HTN_CHECK(result.aborted_task == fixture.take_detour);
    htn_agent_set_authority(agent, 1);
    htn_agent_tick(agent);
    htn_agent_result(agent, &result);
    HTN_CHECK(result.trigger == HTN_TRIGGER_AUTHORITY_GAINED);
    htn_agent_destroy(agent);
}

HTN_TEST(Capi_AgentOptions_AuthorityCallback_IsReadEveryTick) {
    CaseThree fixture;
    ActionLog log;
    htn_agent_options options = fixture.options();
    options.authority = &no_authority;
    htn_agent* agent = fixture.agent(log, options);
    htn_agent_tick(agent);
    htn_tick_result result{};
    htn_agent_result(agent, &result);
    HTN_CHECK(result.skipped_without_authority == 1);
    HTN_CHECK(log.calls.empty());
    htn_agent_destroy(agent);
}

HTN_TEST(Capi_ChannelRaise_ListeningAgent_WritesBlackboardOnce) {
    CaseThree fixture;
    ActionLog log;
    htn_agent* agent = fixture.agent(log, fixture.options());
    htn_channel* channel = htn_channel_create();
    const char* keys[] = {"route_is_dangerous"};
    int64_t listener = 0;
    HTN_CHECK(htn_agent_listen(agent, channel, keys, 1, &listener) == HTN_OK);
    int64_t version = 0;
    htn_state_version(fixture.blackboard, &version);
    const htn_value safe = boolean(false);
    HTN_CHECK(htn_channel_raise(channel, "route_is_dangerous", &safe, nullptr, nullptr) == HTN_OK);
    HTN_CHECK(htn_channel_raise(channel, "route_is_dangerous", &safe, nullptr, nullptr) == HTN_OK);
    HTN_CHECK(htn_channel_raise(channel, "at_exit", &safe, nullptr, nullptr) == HTN_OK);
    int64_t after = 0;
    htn_state_version(fixture.blackboard, &after);
    HTN_CHECK(after == version + 1);
    HTN_CHECK(htn_channel_raise(channel, "  ", &safe, nullptr, nullptr) == HTN_ERR_ARGUMENT);
    htn_agent_destroy(agent);
    HTN_CHECK(htn_channel_raise(channel, "route_is_dangerous", &safe, nullptr, nullptr) == HTN_OK);
    htn_channel_destroy(channel);
}

HTN_TEST(Capi_QueueProcessFrame_BudgetOfOne_PlansOneAgentPerFrame) {
    CaseThree first;
    CaseThree second;
    int64_t now = 0;
    htn_queue* queue = htn_queue_create(1, 0.0, &fake_clock, &now);
    ActionLog log;
    htn_agent_options options = first.options();
    options.planning_queue = queue;
    htn_agent* a = first.agent(log, options);
    htn_agent* b = second.agent(log, options);
    htn_agent_tick(a);
    htn_agent_tick(b);
    HTN_CHECK(htn_queue_pending_count(queue) == 2);
    HTN_CHECK(htn_queue_is_queued(queue, a) == 1);
    std::vector<int32_t> frames;
    int32_t built = 0;
    HTN_CHECK(htn_queue_process_frame(queue, &built) == HTN_OK);
    frames.push_back(built);
    HTN_CHECK(htn_queue_pending_count(queue) == 1);
    htn_agent_tick(a);
    htn_tick_result result{};
    htn_agent_result(a, &result);
    HTN_CHECK(result.trigger == HTN_TRIGGER_NO_PLAN);
    HTN_CHECK(result.task == first.take_detour);
    htn_queue_process_frame(queue, &built);
    frames.push_back(built);
    HTN_CHECK(frames == (std::vector<int32_t>{1, 1}));
    htn_agent_destroy(a);
    htn_queue_destroy(queue);
    HTN_CHECK(htn_agent_tick(b) == HTN_OK);
    htn_agent_destroy(b);
}

HTN_TEST(Capi_QueueCreate_InvalidBudget_ReturnsNull) {
    HTN_CHECK(htn_queue_create(0, 0.0, nullptr, nullptr) == nullptr);
    HTN_CHECK(htn_queue_create(1, -1.0, nullptr, nullptr) == nullptr);
}

HTN_TEST(Capi_AgentTick_WarmIdleTick_DoesNotAllocate) {
    CaseThree fixture;
    ActionLog log;
    log.quiet = true;
    htn_agent* agent = fixture.agent(log, fixture.options());
    htn_agent_tick(agent);
    htn_agent_tick(agent);
    htn_tick_result result{};
    const int64_t before = htn_test::allocation_count();
    htn_agent_tick(agent);
    htn_agent_result(agent, &result);
    const int64_t after = htn_test::allocation_count();
    HTN_CHECK(after == before);
    HTN_CHECK(result.status == HTN_STATUS_RUNNING);
    htn_agent_destroy(agent);
}

HTN_TEST(Capi_AbiVersion_IsEight) { HTN_CHECK(htn_abi_version() == 8 && HTN_ABI_VERSION == 8); }
