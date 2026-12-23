// #22 and #68: the C# HtnAgentControlTests on the core's agent (root changes, requested replans, plan change
// events, construction checks and disposal). `Throws<X>Exception` reads as the status the core returns; an
// action that throws reads as a negative callback return (Status::Callback, the code in ErrorInfo::a); an
// ObjectDisposedException reads as InvalidOperation after dispose. The planner ownership case is not ported:
// the core's planner records no owner (adapters create one planner per agent).
#include <memory>
#include <string>
#include <vector>

#include "agent_support.hpp"
#include "htn/agent.hpp"
#include "test_framework.hpp"

namespace {

using htn_test::AgentKit;
using htn_test::kRunning;
using htn_test::no;
using htn_test::patrol;
using htn_test::prim;
using htn_test::sequence;
using htn_test::yes;

int32_t succeed(const htn::ActionCall& call, void* /*user*/, void* /*context*/, int32_t* out_status) {
    if (call.phase == htn::ActionPhase::Tick) {
        *out_status = static_cast<int32_t>(htn::TaskStatus::Success);
    }
    return 0;
}

}  // namespace

HTN_TEST(SetRootTasks_NextTick_PlansNewRoots) {
    AgentKit kit;
    htn::Agent& agent = kit.agent({patrol(), sequence("guard", {prim("stand")})});
    kit.tick();
    const std::vector<htn::TaskRef> roots{kit.root("guard")};
    htn::ErrorInfo error;
    agent.set_root_tasks(roots, error);

    HTN_CHECK(kit.id(kit.tick().task) == "stand");
}

HTN_TEST(SetRootTasks_WhileRunning_AbortsOnNextTick) {
    AgentKit kit;
    kit.script("walk", {kRunning});
    htn::Agent& agent = kit.agent({patrol(), sequence("guard", {prim("stand")})});
    kit.tick();
    const std::vector<htn::TaskRef> roots{kit.root("guard")};
    htn::ErrorInfo error;
    agent.set_root_tasks(roots, error);
    const bool aborted_before_tick = kit.logged("OnAbort:walk");
    kit.tick();

    HTN_CHECK(!aborted_before_tick && kit.logged("OnAbort:walk"));
}

HTN_TEST(SetRootTasks_TriggerIsRootTasksChanged) {
    AgentKit kit;
    htn::Agent& agent = kit.agent({patrol()});
    kit.tick();
    const std::vector<htn::TaskRef> roots{agent.root_tasks()[0]};
    htn::ErrorInfo error;
    agent.set_root_tasks(roots, error);
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.replanned && result.trigger == htn::ReplanTrigger::RootTasksChanged);
}

HTN_TEST(SetRootTasks_CallerMutatesList_RootsUnchanged) {
    AgentKit kit;
    htn::Agent& agent = kit.agent({patrol()});
    std::vector<htn::TaskRef> roots{kit.root("patrol")};
    htn::ErrorInfo error;
    agent.set_root_tasks(roots, error);
    roots.clear();

    HTN_CHECK(agent.root_tasks().size() == 1 && agent.root_tasks()[0] == kit.root("patrol"));
}

HTN_TEST(RequestReplan_TriggerIsRequested) {
    AgentKit kit;
    htn::Agent& agent = kit.agent({patrol()});
    kit.tick();
    htn::ErrorInfo error;
    agent.request_replan(error);
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.replanned && result.trigger == htn::ReplanTrigger::Requested);
}

HTN_TEST(PlanChanged_Violation_CarriesCutPlanCursor) {
    AgentKit kit;
    kit.set("route_is_dangerous", yes());
    kit.script("take_detour", {kRunning});
    kit.agent({htn_test::reach_exit()});
    kit.tick();
    kit.set("route_is_dangerous", no());
    kit.tick();
    const htn::ExecutablePlan& previous = kit.changes.back().previous_plan;

    HTN_CHECK(kit.id(previous.current()) == "take_detour" && previous.current_started());
}

HTN_TEST(PlanChanged_ActionFailed_PreviousPlanCursorAtFailedTask) {
    AgentKit kit;
    kit.script("look", {htn_test::kFailure});
    kit.agent({patrol()});
    kit.tick_times(3);

    HTN_CHECK(kit.id(kit.changes.back().previous_plan.current()) == "look");
}

HTN_TEST(PlanChanged_NoPlan_NewPlanIsEmpty) {
    AgentKit kit;
    kit.agent({htn_test::impossible()});
    kit.tick();

    HTN_CHECK(kit.changes.size() == 1 && kit.changes[0].new_plan.tasks().empty());
}

HTN_TEST(Constructor_UnregisteredAction_ThrowsInvalidOperationException) {
    const auto domain = htn_test::build_domain({patrol()});
    htn::ActionRegistry registry;
    int32_t index = -1;
    htn::ErrorInfo error;
    registry.add("test.walk", htn::ActionCallback{&succeed, nullptr}, index, error);
    htn::Planner planner(*domain, nullptr);
    htn::WorldState blackboard(domain->symbols());
    const std::vector<htn::TaskRef> roots{htn::TaskRef{htn::TaskKind::Compound, domain->find_compound("patrol")}};
    std::unique_ptr<htn::Agent> agent;
    const htn::Status status =
        htn::Agent::create("other", planner, registry, blackboard, roots, htn::AgentOptions(), nullptr, agent, error);

    HTN_CHECK(status == htn::Status::InvalidOperation
              && error.message
                     == "Primitive tasks [look] have no action or use action ids that are not registered: [test.look]."
              && agent == nullptr);
}

HTN_TEST(Dispose_WhileRunning_CallsOnAbort) {
    AgentKit kit;
    kit.script("walk", {kRunning});
    htn::Agent& agent = kit.agent({patrol()});
    kit.tick();
    htn::ErrorInfo error;
    agent.dispose(error);

    HTN_CHECK(kit.logged("OnAbort:walk"));
}

HTN_TEST(Tick_AfterDispose_ThrowsObjectDisposedException) {
    AgentKit kit;
    htn::Agent& agent = kit.agent({patrol()});
    htn::ErrorInfo error;
    agent.dispose(error);

    HTN_CHECK(agent.tick(error) == htn::Status::InvalidOperation);
}

HTN_TEST(Tick_ActionThrows_PropagatesException) {
    AgentKit kit;
    kit.script("walk", {htn_test::kThrow});
    kit.agent({patrol()});
    kit.tick();

    HTN_CHECK(kit.status == htn::Status::Callback && kit.error.a == htn_test::kThrow);
}
