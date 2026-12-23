// #22 and #68: every test of the C# HtnAgentStopTests on the core's agent (stop reasons and clearing a stop).
#include <vector>

#include "agent_support.hpp"
#include "htn/agent.hpp"
#include "test_framework.hpp"

namespace {

using htn_test::AgentKit;
using htn_test::kFailure;
using htn_test::KitOptions;
using htn_test::kRunning;
using htn_test::kSuccess;
using htn_test::patrol;
using htn_test::yes;

KitOptions goal() {
    KitOptions options;
    options.goal = htn_test::needs("at_goal", yes());
    return options;
}

}  // namespace

HTN_TEST(Tick_GoalHolds_StopsWithGoalReached) {
    AgentKit kit;
    kit.set("at_goal", yes());
    kit.agent({patrol()}, goal());
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.has_stop_reason && result.stop_reason == htn::AgentStopReason::GoalReached);
}

HTN_TEST(Tick_GoalHoldsWhileRunning_AbortsAction) {
    AgentKit kit;
    kit.script("walk", {kRunning});
    kit.agent({patrol()}, goal());
    kit.tick();
    kit.set("at_goal", yes());
    kit.tick();

    HTN_CHECK(kit.logged("OnAbort:walk"));
}

HTN_TEST(Tick_PlannerReturnsNoTask_StopsWithNoPlan) {
    AgentKit kit;
    kit.agent({htn_test::impossible()});
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.has_stop_reason && result.stop_reason == htn::AgentStopReason::NoPlan);
}

HTN_TEST(Tick_AllRootsEmptyMethods_StopsWithNoPlan) {
    AgentKit kit;
    kit.agent({htn_test::sequence("idle")});
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.has_stop_reason && result.stop_reason == htn::AgentStopReason::NoPlan);
}

HTN_TEST(Tick_FiveConsecutiveFailures_StopsWithStalled) {
    AgentKit kit;
    kit.script("walk", {kFailure, kFailure, kFailure, kFailure, kFailure});
    kit.agent({patrol()});
    const htn::AgentTickResult& result = kit.tick_times(5);

    HTN_CHECK(result.has_stop_reason && result.stop_reason == htn::AgentStopReason::Stalled
              && result.message == "Stalled after 5 failing ticks.");
}

HTN_TEST(Tick_FailureThenSuccess_ResetsStallCounter) {
    AgentKit kit;
    kit.script("walk", {kFailure, kFailure, kSuccess, kFailure, kFailure});
    kit.script("look", {kFailure});
    KitOptions options;
    options.stall_limit = 3;
    htn::Agent& agent = kit.agent({patrol()}, options);
    kit.tick_times(5);

    HTN_CHECK(!agent.is_stopped());
}

HTN_TEST(Tick_Stopped_RaisesStoppedOnce) {
    AgentKit kit;
    kit.agent({htn_test::impossible()});
    kit.tick_times(3);

    HTN_CHECK(kit.stops == std::vector<htn::AgentStopReason>{htn::AgentStopReason::NoPlan});
}

HTN_TEST(Tick_AfterStop_ReturnsStopReasonWithoutExecuting) {
    AgentKit kit;
    kit.set("at_goal", yes());
    kit.agent({patrol()}, goal());
    kit.tick();
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.has_stop_reason && result.stop_reason == htn::AgentStopReason::GoalReached && result.task == -1
              && result.message == "Goal reached.");
}

HTN_TEST(Tick_AfterStop_DoesNotIncrementTickCount) {
    AgentKit kit;
    htn::Agent& agent = kit.agent({htn_test::impossible()});
    kit.tick_times(3);

    HTN_CHECK(agent.tick_count() == 1);
}

HTN_TEST(Resume_AfterNoPlan_ReplansNextTick) {
    AgentKit kit;
    htn::Agent& agent = kit.agent({htn_test::impossible()});
    kit.tick();
    kit.set("never", yes());
    htn::ErrorInfo error;
    agent.resume(error);
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.replanned && result.trigger == htn::ReplanTrigger::Requested);
}

HTN_TEST(RequestReplan_AfterGoalReached_ClearsStop) {
    AgentKit kit;
    kit.set("at_goal", yes());
    htn::Agent& agent = kit.agent({patrol()}, goal());
    kit.tick();
    htn::ErrorInfo error;
    agent.request_replan(error);

    HTN_CHECK(!agent.is_stopped());
}
