// #18: every test of the C# PlanningCostRecorderTests (Attach_DisposeHandle reads as resetting the set).
#include <vector>

#include "htn/planner.hpp"
#include "htn/planning_cost.hpp"
#include "planning_support.hpp"
#include "test_framework.hpp"

using htn::PlanningCost;
using htn::PlanningCostRecorder;
using htn_test::PlanDomain;

namespace {

// Stats with `feasible` and `tried` entries (method 0), as the C# test's arrays of nulls.
struct StatsData {
    std::vector<int32_t> feasible;
    std::vector<int32_t> tried;
    htn::PlanningStats view;

    StatsData(int feasible_count, int tried_count, int32_t backtracks, int32_t depth)
        : feasible(static_cast<std::size_t>(feasible_count), 0), tried(static_cast<std::size_t>(tried_count), 0) {
        view = htn::PlanningStats{0, feasible, tried, backtracks, depth};
    }
};

void plan_key_door(htn::Planner& planner, PlanDomain& d) {
    const htn::TaskRef roots[] = {d.task("escape")};
    planner.plan(*d.state, roots);
}

}  // namespace

HTN_TEST(Snapshot_NoPlans_ReturnsZeros) {
    const PlanningCost cost = PlanningCostRecorder().snapshot();
    HTN_CHECK(cost == PlanningCost{} && cost.replans() == 0);
}

HTN_TEST(Snapshot_ThreePlans_ReplansIsTwo) {
    PlanningCostRecorder recorder;
    for (int i = 0; i < 3; ++i) {
        recorder.on_plan_built(StatsData(1, 1, 0, 0).view);
    }
    HTN_CHECK(recorder.snapshot().replans() == 2);
}

HTN_TEST(Snapshot_TwoStats_SumsFeasibleAndTried) {
    PlanningCostRecorder recorder;
    recorder.on_plan_built(StatsData(3, 1, 0, 0).view);
    recorder.on_plan_built(StatsData(2, 2, 1, 0).view);
    HTN_CHECK(recorder.snapshot().feasible_methods == 5 && recorder.snapshot().tried_methods == 3);
}

HTN_TEST(Snapshot_TwoStats_TakesMaximumDepth) {
    PlanningCostRecorder recorder;
    recorder.on_plan_built(StatsData(1, 1, 0, 3).view);
    recorder.on_plan_built(StatsData(1, 1, 0, 1).view);
    HTN_CHECK(recorder.snapshot().max_depth == 3);
}

HTN_TEST(OnPlanDecided_SingleCandidate_IsNotADecision) {
    PlanningCostRecorder recorder;
    const std::vector<int32_t> candidates{0};
    const std::vector<htn::Decomposition> records{htn::Decomposition{0, 0, 0, 0, 0, 0, 1, 0}};
    recorder.on_plan_decided(htn::PlanDecision{records, candidates});
    HTN_CHECK(recorder.snapshot().decisions == 0);
}

HTN_TEST(OnPlanDecided_TwoCandidates_IsADecision) {
    PlanningCostRecorder recorder;
    const std::vector<int32_t> candidates{0, 1};
    const std::vector<htn::Decomposition> records{htn::Decomposition{0, 0, 0, 0, 0, 0, 2, 0}};
    recorder.on_plan_decided(htn::PlanDecision{records, candidates});
    HTN_CHECK(recorder.snapshot().decisions == 1);
}

HTN_TEST(Attach_DisposeHandle_StopsRecording) {
    PlanDomain d = htn_test::key_door();
    htn::Planner planner(*d.domain, htn::Planner::kDefaultDepth);
    PlanningCostRecorder recorder;
    recorder.attach(planner).reset();
    plan_key_door(planner, d);
    HTN_CHECK(recorder.snapshot().plans_built == 0);
}

HTN_TEST(Attach_TwoPlanners_SumsBoth) {
    PlanDomain first_domain = htn_test::key_door();
    PlanDomain second_domain = htn_test::key_door();
    htn::Planner first(*first_domain.domain, htn::Planner::kDefaultDepth);
    htn::Planner second(*second_domain.domain, htn::Planner::kDefaultDepth);
    PlanningCostRecorder recorder;
    const htn::EventSubscriptionSet a = recorder.attach(first);
    const htn::EventSubscriptionSet b = recorder.attach(second);
    plan_key_door(first, first_domain);
    plan_key_door(second, second_domain);
    HTN_CHECK(recorder.snapshot().plans_built == 2 && recorder.snapshot().feasible_methods == 6);
}

HTN_TEST(Reset_AfterPlans_ReturnsZeros) {
    PlanningCostRecorder recorder;
    recorder.on_plan_built(StatsData(1, 1, 0, 0).view);
    recorder.reset();
    HTN_CHECK(recorder.snapshot().plans_built == 0);
}

HTN_TEST(ToString_OnePlan_UsesSingularNouns) {
    const PlanningCost cost{1, 500, 1, 1, 1, 0, 1};
    HTN_CHECK(
        cost.to_string()
        == "Planning: 1 plan (0 replans), 1 of 1 feasible method tried, 1 backtrack, depth 0, 1 decision, 0.05 ms");
}

HTN_TEST(ToString_ThreePlans_UsesPluralNouns) {
    const PlanningCost cost{3, 1200, 7, 4, 0, 1, 2};
    HTN_CHECK(cost.to_string() ==
              "Planning: 3 plans (2 replans), 4 of 7 feasible methods tried, 0 backtracks, depth 1, 2 decisions, "
              "0.12 ms");
}

HTN_TEST(ToString_Milliseconds_RoundHalfAwayFromZero) {
    PlanningCost cost;
    cost.total_duration_ticks = 1250;
    const bool tie = cost.to_string().ends_with(", 0.13 ms");
    cost.total_duration_ticks = 1249;
    const bool below = cost.to_string().ends_with(", 0.12 ms");
    cost.total_duration_ticks = 123456789;
    const bool large = cost.to_string().ends_with(", 12345.68 ms");
    HTN_CHECK(tie && below && large);
}

HTN_TEST(Attach_KeyDoorPlan_CountsTheConformanceCost) {
    PlanDomain d = htn_test::key_door();
    htn::Planner planner(*d.domain, htn::Planner::kDefaultDepth);
    PlanningCostRecorder recorder;
    const htn::EventSubscriptionSet attached = recorder.attach(planner);
    plan_key_door(planner, d);
    const PlanningCost cost = recorder.snapshot();
    HTN_CHECK(cost.plans_built == 1 && cost.feasible_methods == 3 && cost.tried_methods == 3 && cost.backtracks == 0
              && cost.max_depth == 1 && cost.decisions == 0);
}
