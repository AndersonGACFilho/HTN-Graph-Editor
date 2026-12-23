// #22 and #68: every test of the C# HtnAgentTickTests on the core's agent (planning, execution, validation and
// replanning), the conformance case 3 worked example tick by tick, and the warm idle tick allocation case.
#include <cstdint>
#include <string>
#include <vector>

#include "agent_support.hpp"
#include "allocation_counter.hpp"
#include "htn/agent.hpp"
#include "htn/strategies.hpp"
#include "test_framework.hpp"

namespace {

using htn_test::AgentKit;
using htn_test::KitOptions;
using htn_test::kRunning;
using htn_test::no;
using htn_test::num;
using htn_test::patrol;
using htn_test::prim;
using htn_test::sequence;
using htn_test::set_to;
using htn_test::yes;

std::vector<std::string> run_wander() {
    htn::RandomStrategy strategy(7);
    AgentKit kit;
    kit.agent({htn_test::wander()}, {}, &strategy);
    std::vector<std::string> out;
    for (int32_t i = 0; i < 12; ++i) {
        out.push_back(kit.id(kit.tick().task));
    }
    return out;
}

}  // namespace

HTN_TEST(Tick_FirstTick_Replans) {
    AgentKit kit;
    kit.agent({patrol()});

    HTN_CHECK(kit.tick().replanned);
}

HTN_TEST(Tick_FirstTick_TriggerIsNoPlan) {
    AgentKit kit;
    kit.agent({patrol()});

    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.replanned && result.trigger == htn::ReplanTrigger::NoPlan);
}

HTN_TEST(Tick_FirstTick_ExecutesFirstPrimitive) {
    AgentKit kit;
    kit.agent({patrol()});

    HTN_CHECK(kit.id(kit.tick().task) == "walk");
}

HTN_TEST(Tick_Running_KeepsSameTaskNextTick) {
    AgentKit kit;
    kit.script("walk", {kRunning});
    kit.agent({patrol()});
    kit.tick();

    HTN_CHECK(kit.id(kit.tick().task) == "walk");
}

HTN_TEST(Tick_Running_CallsOnStartOnce) {
    AgentKit kit;
    kit.script("walk", {kRunning, kRunning});
    kit.agent({patrol()});
    kit.tick_times(2);

    HTN_CHECK(kit.count("OnStart:walk") == 1);
}

HTN_TEST(Tick_Success_AdvancesCursor) {
    AgentKit kit;
    kit.agent({patrol()});

    HTN_CHECK(kit.ids(kit.tick().remaining_plan()) == std::vector<std::string>{"look"});
}

HTN_TEST(Tick_SuccessWithPlanAndExecuteEffect_WritesBlackboard) {
    AgentKit kit;
    kit.agent({sequence("fetch", {prim("pick", {}, {set_to("has_key", yes(), htn::EffectType::PlanAndExecute)})})});
    kit.tick();

    HTN_CHECK(kit.has("has_key"));
}

HTN_TEST(Tick_SuccessWithPlanOnlyEffect_LeavesBlackboard) {
    AgentKit kit;
    kit.agent({sequence("fetch", {prim("pick", {}, {set_to("has_key", yes(), htn::EffectType::PlanOnly)})})});
    kit.tick();

    HTN_CHECK(!kit.has("has_key"));
}

HTN_TEST(Tick_Failure_EmptiesRemainingPlan) {
    AgentKit kit;
    kit.script("walk", {htn_test::kFailure});
    kit.agent({patrol()});

    HTN_CHECK(kit.tick().remaining_plan().empty());
}

HTN_TEST(Tick_AfterFailure_ReplansWithActionFailedTrigger) {
    AgentKit kit;
    kit.script("walk", {htn_test::kFailure});
    kit.agent({patrol()});
    kit.tick();
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.replanned && result.trigger == htn::ReplanTrigger::ActionFailed);
}

HTN_TEST(Tick_PlanCompleted_ReplansFromRoots) {
    AgentKit kit;
    kit.agent({patrol()});
    const htn::AgentTickResult& result = kit.tick_times(3);

    HTN_CHECK(result.replanned && result.trigger == htn::ReplanTrigger::PlanCompleted);
}

HTN_TEST(Tick_NoBlackboardChange_DoesNotValidate) {
    AgentKit kit;
    kit.script("walk", {kRunning, kRunning});
    kit.agent({patrol()});
    kit.tick_times(3);

    HTN_CHECK(kit.validations == 0);
}

HTN_TEST(Tick_BlackboardChanged_Validates) {
    AgentKit kit;
    kit.script("walk", {kRunning, kRunning});
    kit.agent({patrol()});
    kit.tick();
    kit.set("noise", num(1));
    kit.tick();

    HTN_CHECK(kit.validations == 1);
}

HTN_TEST(Tick_ActionEndedPreviousTick_Validates) {
    AgentKit kit;
    kit.agent({patrol()});
    kit.tick();
    kit.tick();

    HTN_CHECK(kit.validations == 1);
}

HTN_TEST(Tick_ValidateEveryTickOption_ValidatesWithoutChange) {
    AgentKit kit;
    kit.script("walk", {kRunning, kRunning, kRunning});
    KitOptions options;
    options.validate_only_when_changed = false;
    kit.agent({patrol()}, options);
    kit.tick_times(3);

    HTN_CHECK(kit.validations == 2);
}

HTN_TEST(Tick_InfeasibleTask_ReplansSameTick) {
    AgentKit kit;
    kit.set("door_locked", no());
    kit.script("walk", {kRunning});
    kit.agent({htn_test::enter()});
    kit.tick();
    kit.set("door_locked", yes());
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.replanned && result.trigger == htn::ReplanTrigger::InfeasibleTask && result.violation != nullptr
              && result.violation->violation().kind == htn::PlanViolationKind::InfeasibleTask);
}

HTN_TEST(Tick_UnjustifiedMethod_ReplansSameTick) {
    AgentKit kit;
    kit.set("route_is_dangerous", yes());
    kit.script("take_detour", {kRunning});
    kit.agent({htn_test::reach_exit()});
    kit.tick();
    kit.set("route_is_dangerous", no());
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.replanned && result.trigger == htn::ReplanTrigger::UnjustifiedMethod
              && kit.id(result.task) == "walk_direct");
}

HTN_TEST(Tick_ViolationWhileRunning_CallsOnAbort) {
    AgentKit kit;
    kit.set("route_is_dangerous", yes());
    kit.script("take_detour", {kRunning});
    kit.agent({htn_test::reach_exit()});
    kit.tick();
    kit.set("route_is_dangerous", no());
    kit.tick();

    HTN_CHECK(kit.log
              == std::vector<std::string>({"OnStart:take_detour", "Tick:take_detour", "OnAbort:take_detour",
                                           "OnStart:walk_direct", "Tick:walk_direct", "OnEnd:walk_direct:Success"}));
}

HTN_TEST(Tick_ViolationWhileRunning_ReportsAbortedTask) {
    AgentKit kit;
    kit.set("route_is_dangerous", yes());
    kit.script("take_detour", {kRunning});
    kit.agent({htn_test::reach_exit()});
    kit.tick();
    kit.set("route_is_dangerous", no());

    HTN_CHECK(kit.id(kit.tick().aborted_task) == "take_detour");
}

HTN_TEST(Tick_ViolationBeforeStart_DoesNotCallOnAbort) {
    AgentKit kit;
    kit.set("door_locked", no());
    kit.agent({htn_test::enter()});
    kit.tick();
    kit.set("door_locked", yes());
    kit.tick();

    HTN_CHECK(!kit.logged("OnAbort:walk") && !kit.logged("OnAbort:open_door"));
}

HTN_TEST(Tick_BlackboardChanged_RaisesBlackboardChanged) {
    AgentKit kit;
    kit.script("walk", {kRunning, kRunning});
    kit.agent({patrol()});
    kit.tick();
    kit.set("noise", num(1));
    kit.tick();

    HTN_CHECK(!kit.snapshots.empty() && kit.snapshots.back()->has(kit.domain().symbols().keys.find("noise")));
}

HTN_TEST(Tick_TwoAgentsSameSeed_ProduceSameResults) { HTN_CHECK(run_wander() == run_wander()); }

// #22 worked example (conformance case 3): tick 1 plans [take_detour, cross_detour] with NoPlan and
// take_detour runs; route_is_dangerous turns false; tick 2 reports UnjustifiedMethod on reach_exit.safe_route,
// aborts take_detour, replans [walk_direct], raises the plan change and executes walk_direct.
HTN_TEST(Tick_CaseThreeWorkedExample_FollowsSpec) {
    AgentKit kit;
    kit.set("route_is_dangerous", yes());
    kit.script("take_detour", {kRunning});
    kit.agent({htn_test::reach_exit()});
    const htn::AgentTickResult& first = kit.tick();
    const bool tick_one = first.replanned && first.trigger == htn::ReplanTrigger::NoPlan
                          && kit.ids(first.planned_tasks()) == std::vector<std::string>({"take_detour", "cross_detour"})
                          && kit.id(first.task) == "take_detour" && first.has_status
                          && first.status == htn::TaskStatus::Running;
    kit.set("route_is_dangerous", no());
    const htn::AgentTickResult& second = kit.tick();
    const htn::Domain& domain = kit.domain();
    const bool tick_two = second.replanned && second.trigger == htn::ReplanTrigger::UnjustifiedMethod
                          && second.violation != nullptr
                          && second.violation->violation().kind == htn::PlanViolationKind::UnjustifiedMethod
                          && second.violation->violation().method == domain.find_method("reach_exit.safe_route")
                          && kit.id(second.aborted_task) == "take_detour"
                          && kit.ids(second.planned_tasks()) == std::vector<std::string>({"walk_direct"})
                          && kit.id(second.task) == "walk_direct" && second.status == htn::TaskStatus::Success;
    const bool changed = kit.changes.size() == 2 && kit.changes[1].trigger == htn::ReplanTrigger::UnjustifiedMethod
                         && kit.ids(kit.changes[1].new_plan.tasks()) == std::vector<std::string>({"walk_direct"});

    HTN_CHECK(tick_one && tick_two && changed);
}

// #22 rule 24 and #68: a tick that neither replans nor sees a change, with a running action, allocates nothing.
HTN_TEST(Tick_WarmIdleTick_DoesNotAllocate) {
    AgentKit kit;
    kit.log_calls = false;
    kit.record_events = false;
    kit.script("walk", std::vector<int32_t>(64, kRunning));
    htn::Agent& agent = kit.agent({patrol()});
    kit.tick_times(4);
    htn::ErrorInfo error;
    const int64_t before = htn_test::allocation_count();
    const htn::Status status = agent.tick(error);
    const int64_t allocated = htn_test::allocation_count() - before;

    HTN_CHECK(status == htn::Status::Ok && allocated == 0 && agent.last_result().status == htn::TaskStatus::Running);
}
