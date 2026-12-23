// #24 and #68: every test of the C# AuthorityTests on the core's agent. Authority is a value the engine writes
// (Agent::set_authority, ADR 0002 decision 3) or an AuthorityCallback (the C# SwitchableAuthority double):
// most cases switch the value, the planner and queue cases switch a callback, so both paths are covered.
// LocalAuthority reads as an agent without a callback whose value was never written.
#include <cstdint>

#include "agent_support.hpp"
#include "htn/agent.hpp"
#include "test_framework.hpp"

namespace {

using htn_test::AgentKit;
using htn_test::kFailure;
using htn_test::KitOptions;
using htn_test::kRunning;
using htn_test::patrol;
using htn_test::SwitchableAuthority;
using htn_test::yes;

KitOptions with_authority(SwitchableAuthority& authority) {
    KitOptions options;
    options.authority = authority.callback();
    return options;
}

}  // namespace

HTN_TEST(Tick_WithoutAuthority_DoesNotPlan) {
    SwitchableAuthority authority;
    authority.has_authority = false;
    AgentKit kit;
    kit.agent({patrol()}, with_authority(authority));
    int32_t plans = 0;
    const htn::EventSubscription subscription =
        kit.planner().plan_built().subscribe([&plans](const htn::PlanningStats&) { ++plans; });
    kit.tick();

    HTN_CHECK(plans == 0);
}

HTN_TEST(Tick_WithoutAuthority_DoesNotExecute) {
    AgentKit kit;
    htn::Agent& agent = kit.agent({patrol()});
    agent.set_authority(false);
    kit.tick();

    HTN_CHECK(kit.log.empty() && kit.rents == 0);
}

HTN_TEST(Tick_WithoutAuthority_ReportsSkipped) {
    AgentKit kit;
    htn::Agent& agent = kit.agent({patrol()});
    agent.set_authority(false);

    HTN_CHECK(kit.tick().skipped_without_authority);
}

HTN_TEST(Tick_LosesAuthorityWhileRunning_CallsOnAbortOnce) {
    AgentKit kit;
    kit.script("walk", {kRunning});
    htn::Agent& agent = kit.agent({patrol()});
    kit.tick();
    agent.set_authority(false);
    kit.tick_times(3);

    HTN_CHECK(kit.count("OnAbort:walk") == 1);
}

HTN_TEST(Tick_LosesAuthority_ClearsPlan) {
    AgentKit kit;
    htn::Agent& agent = kit.agent({patrol()});
    kit.tick();
    agent.set_authority(false);
    kit.tick();

    HTN_CHECK(agent.plan().tasks().empty());
}

HTN_TEST(Tick_RegainsAuthority_ReplansWithAuthorityGained) {
    AgentKit kit;
    htn::Agent& agent = kit.agent({patrol()});
    kit.tick();
    agent.set_authority(false);
    kit.tick();
    agent.set_authority(true);
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.replanned && result.trigger == htn::ReplanTrigger::AuthorityGained);
}

HTN_TEST(Tick_WithoutAuthority_DoesNotCountStall) {
    AgentKit kit;
    kit.script("walk", {kFailure});
    KitOptions options;
    options.stall_limit = 2;
    htn::Agent& agent = kit.agent({patrol()}, options);
    kit.tick();
    agent.set_authority(false);
    kit.tick_times(3);

    HTN_CHECK(!agent.is_stopped());
}

HTN_TEST(Tick_WithoutAuthority_SharedFactStillWritten) {
    AgentKit kit;
    htn::SharedFactChannel channel;
    htn::Agent& agent = kit.agent({patrol()});
    agent.set_authority(false);
    int64_t listener = 0;
    htn::ErrorInfo error;
    agent.listen_to(channel, nullptr, listener, error);
    kit.tick();
    htn_test::raise(channel, "alarm_raised", yes());

    HTN_CHECK(kit.has("alarm_raised"));
}

HTN_TEST(ProcessFrame_QueuedAgentWithoutAuthority_IsDropped) {
    const auto queue = htn_test::make_queue();
    SwitchableAuthority authority;
    AgentKit kit;
    KitOptions options = with_authority(authority);
    options.planning_queue = queue.get();
    kit.agent({patrol()}, options);
    kit.tick();
    authority.has_authority = false;
    const int32_t built = htn_test::process_frame(*queue);

    HTN_CHECK(built == 0 && queue->pending_count() == 0);
}

HTN_TEST(Options_NoAuthorityGiven_UsesLocalAuthority) {
    const htn::AgentOptions options;

    HTN_CHECK(options.authority.fn == nullptr);
}

HTN_TEST(LocalAuthority_HasAuthority_ReturnsTrue) {
    AgentKit kit;
    htn::Agent& agent = kit.agent({patrol()});
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(!result.skipped_without_authority && agent.had_authority());
}

// The value path of the queue case: an agent whose engine wrote no authority is dropped as well.
HTN_TEST(ProcessFrame_QueuedAgentWithoutAuthorityValue_IsDropped) {
    const auto queue = htn_test::make_queue();
    AgentKit kit;
    KitOptions options;
    options.planning_queue = queue.get();
    htn::Agent& agent = kit.agent({patrol()}, options);
    kit.tick();
    agent.set_authority(false);
    const int32_t built = htn_test::process_frame(*queue);

    HTN_CHECK(built == 0 && queue->pending_count() == 0);
}
