// #18: every test of the C# PlannerEventsTests: the plan-built and plan-decided events, the counters of
// PlanningStats, and subscriber presence read at the start of a call.
#include <memory>
#include <string>
#include <vector>

#include "allocation_counter.hpp"
#include "htn/planner.hpp"
#include "htn/strategies.hpp"
#include "planning_support.hpp"
#include "test_framework.hpp"

using htn::Planner;
using htn::Status;
using htn::TaskRef;
using htn_test::PlanDomain;

namespace {

// The stats of one call, copied out of the view.
struct Stats {
    bool raised = false;
    std::vector<std::string> feasible;
    std::vector<std::string> tried;
    int32_t backtracks = -1;
    int32_t max_depth = -1;
};

Stats plan_stats(PlanDomain& d, std::string_view root, htn::MethodSelectionStrategy* strategy = nullptr,
                 int32_t max_depth = Planner::kDefaultDepth) {
    Planner planner(*d.domain, strategy, htn::PlannerOptions{max_depth});
    Stats stats;
    const auto subscription = planner.plan_built().subscribe([&](const htn::PlanningStats& s) {
        stats.raised = true;
        stats.feasible = htn_test::method_ids(*d.domain, s.feasible_methods);
        stats.tried = htn_test::method_ids(*d.domain, s.tried_methods);
        stats.backtracks = s.backtracks;
        stats.max_depth = s.max_depth;
    });
    const TaskRef roots[] = {d.task(root)};
    planner.plan(*d.state, roots);
    return stats;
}

// Conformance case 9: the declared heuristic scores berries 1, wood 2, stone 1 (water unscored, 0).
Stats case_nine_stats() {
    PlanDomain d = htn_test::gather();
    htn::DeclaredHeuristicStrategy strategy;
    htn::ErrorInfo error;
    strategy.add("gather.berries", htn::MethodScore::constant(1), error);
    strategy.add("gather.wood", htn::MethodScore::constant(2), error);
    strategy.add("gather.stone", htn::MethodScore::constant(1), error);
    return plan_stats(d, "gather", &strategy);
}

std::vector<std::string> decided(PlanDomain& d, std::span<const TaskRef> roots, bool* raised = nullptr) {
    Planner planner(*d.domain, Planner::kDefaultDepth);
    std::vector<std::string> methods;
    bool was_raised = false;
    const auto subscription = planner.plan_decided().subscribe([&](const htn::PlanDecision& decision) {
        was_raised = true;
        for (const htn::Decomposition& record : decision.records) {
            methods.push_back(d.domain->method(record.method).id);
        }
    });
    planner.plan(*d.state, roots);
    if (raised != nullptr) {
        *raised = was_raised;
    }
    return methods;
}

int64_t allocations_over_calls(Planner& planner, PlanDomain& d) {
    const TaskRef roots[] = {d.task("escape")};
    planner.plan(*d.state, roots);
    const int64_t before = htn_test::allocation_count();
    for (int i = 0; i < 1000; ++i) {
        planner.plan(*d.state, roots);
    }
    return htn_test::allocation_count() - before;
}

}  // namespace

HTN_TEST(Plan_WithPlan_RaisesPlanBuiltOnce) {
    PlanDomain d = htn_test::key_door();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    int count = 0;
    const auto subscription = planner.plan_built().subscribe([&](const htn::PlanningStats&) { ++count; });
    const TaskRef roots[] = {d.task("escape")};
    planner.plan(*d.state, roots);
    HTN_CHECK(count == 1);
}

HTN_TEST(Plan_WithPlan_RaisesPlanDecidedAfterPlanBuilt) {
    PlanDomain d = htn_test::key_door();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    std::vector<std::string> order;
    const auto decided_sub =
        planner.plan_decided().subscribe([&](const htn::PlanDecision&) { order.push_back("decided"); });
    const auto built_sub = planner.plan_built().subscribe([&](const htn::PlanningStats&) { order.push_back("built"); });
    const TaskRef roots[] = {d.task("escape")};
    planner.plan(*d.state, roots);
    HTN_CHECK(order == (std::vector<std::string>{"built", "decided"}));
}

HTN_TEST(Plan_NoPlan_StillRaisesPlanBuilt) {
    PlanDomain d = htn_test::key_door();
    htn::WorldState empty(d.domain->symbols());
    d.state->assign(empty);
    HTN_CHECK(plan_stats(d, "escape").raised);
}

HTN_TEST(Plan_FirstRootFails_PlanDecidedIsEmpty) {
    PlanDomain d = htn_test::key_door();
    htn::WorldState empty(d.domain->symbols());
    d.state->assign(empty);
    bool raised = false;
    const TaskRef roots[] = {d.task("escape")};
    HTN_CHECK(decided(d, roots, &raised).empty() && raised);
}

HTN_TEST(Plan_SecondRootFails_PlanDecidedCarriesPrefixRecords) {
    PlanDomain d = htn_test::three_roots(2);
    const TaskRef roots[] = {d.task("r1"), d.task("r2")};
    HTN_CHECK(decided(d, roots) == std::vector<std::string>{"r1.go"});
}

HTN_TEST(Plan_Backtracking_PlanDecidedOmitsAbandonedRecords) {
    PlanDomain d = htn_test::gather();
    const TaskRef roots[] = {d.task("gather")};
    HTN_CHECK(decided(d, roots) == std::vector<std::string>{"gather.berries"});
}

HTN_TEST(Plan_StrategyThrows_RaisesNoPlanBuilt) {
    PlanDomain d = htn_test::pick(2);
    htn_test::DropFirstStrategy strategy;
    Planner planner(*d.domain, &strategy);
    int count = 0;
    const auto built = planner.plan_built().subscribe([&](const htn::PlanningStats&) { ++count; });
    const auto decided_sub = planner.plan_decided().subscribe([&](const htn::PlanDecision&) { ++count; });
    const TaskRef roots[] = {d.task("pick")};
    HTN_CHECK(planner.plan(*d.state, roots) == Status::MethodOrdering && count == 0);
}

HTN_TEST(Plan_CaseNineDomain_FeasibleIdsInDeclarationOrder) {
    HTN_CHECK(case_nine_stats().feasible
              == (std::vector<std::string>{"gather.water", "gather.berries", "gather.wood", "gather.stone"}));
}

HTN_TEST(Plan_CaseNineDomain_TriedIdsInAttemptOrder) {
    HTN_CHECK(case_nine_stats().tried == (std::vector<std::string>{"gather.water", "gather.berries"}));
}

HTN_TEST(Plan_CaseNineDomain_CountsOneBacktrack) { HTN_CHECK(case_nine_stats().backtracks == 1); }

HTN_TEST(Plan_KeyDoorDomain_MaxDepthIsOne) {
    PlanDomain d = htn_test::key_door();
    HTN_CHECK(plan_stats(d, "escape").max_depth == 1);
}

HTN_TEST(Plan_KeyDoorDomain_CountsMatchConformanceCaseOne) {
    PlanDomain d = htn_test::key_door();
    const Stats stats = plan_stats(d, "escape");
    const std::vector<std::string> expected{"escape.prepare_and_exit", "ensure_has_key.acquire_key",
                                            "ensure_door_open.open_door"};
    HTN_CHECK(stats.feasible == expected && stats.tried == expected && stats.backtracks == 0);
}

HTN_TEST(Plan_AbandonedBranch_FeasibleIdsIncludeIt) {
    htn::DomainBuilder b("Test", "test");
    b.key("has_bucket");
    auto gather = b.compound("gather", "gather");
    gather.method("gather.water", "gather.water").call("water");
    gather.method("gather.berries", "gather.berries").action("pick", "pick");
    auto bucket = b.compound("water", "water").method("water.fetch", "water.fetch").action("use_bucket", "use_bucket");
    htn_test::is(bucket, b, "has_bucket", htn_test::yes(), "True");
    PlanDomain d(b);
    HTN_CHECK(plan_stats(d, "gather").feasible
              == (std::vector<std::string>{"gather.water", "gather.berries", "water.fetch"}));
}

HTN_TEST(Plan_DepthLimitReached_DoesNotCountRejectedCompound) {
    PlanDomain d = htn_test::loop();
    HTN_CHECK(plan_stats(d, "loop", nullptr, 3).max_depth == 2);
}

HTN_TEST(Plan_CompoundWithoutFeasibleMethod_CountsItsDepth) {
    htn::DomainBuilder b("Test", "test");
    b.key("open");
    auto root = b.compound("root", "root");
    root.method("root.go", "root.go").call("blocked");
    root.method("root.other", "root.other").action("b", "b");
    auto go = b.compound("blocked", "blocked").method("blocked.go", "blocked.go");
    htn_test::is(go, b, "open", htn_test::yes(), "True");
    go.action("a", "a");
    PlanDomain d(b);
    HTN_CHECK(plan_stats(d, "root").max_depth == 1);
}

HTN_TEST(Plan_SubscriberAddedDuringCall_ReceivesNextCallOnly) {
    PlanDomain d = htn_test::key_door();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    int late = 0;
    bool added = false;
    htn::EventSubscription late_subscription;
    const auto trace = planner.trace_recorded().subscribe([&](const htn::PlanningTraceEntry&) {
        if (!added) {
            added = true;
            late_subscription = planner.plan_built().subscribe([&](const htn::PlanningStats&) { ++late; });
        }
    });
    const TaskRef roots[] = {d.task("escape")};
    planner.plan(*d.state, roots);
    planner.plan(*d.state, roots);
    HTN_CHECK(late == 1);
}

HTN_TEST(Plan_NoSubscribers_AllocatesLessThanWithSubscribers) {
    PlanDomain d = htn_test::key_door();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    const int64_t without = allocations_over_calls(planner, d);
    // Subscribers that keep what they receive, as the C# test's lists do.
    std::vector<std::vector<int32_t>> kept;
    const auto built = planner.plan_built().subscribe(
        [&](const htn::PlanningStats& s) { kept.emplace_back(s.feasible_methods.begin(), s.feasible_methods.end()); });
    const auto decided_sub = planner.plan_decided().subscribe(
        [&](const htn::PlanDecision& p) { kept.emplace_back(p.candidates.begin(), p.candidates.end()); });
    const auto traced = planner.trace_recorded().subscribe(
        [&](const htn::PlanningTraceEntry& e) { kept.emplace_back(e.offered.begin(), e.offered.end()); });
    const int64_t with = allocations_over_calls(planner, d);
    HTN_CHECK(without == 0 && without < with);
}

HTN_TEST(Plan_HandlerAborts_FailsWithCallbackAndRaisesNoPlanDecided) {
    PlanDomain d = htn_test::key_door();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    int decided_count = 0;
    const auto built = planner.plan_built().subscribe([&](const htn::PlanningStats&) { planner.abort_plan(-7); });
    const auto decided_sub = planner.plan_decided().subscribe([&](const htn::PlanDecision&) { ++decided_count; });
    const TaskRef roots[] = {d.task("escape")};
    HTN_CHECK(planner.plan(*d.state, roots) == Status::Callback && planner.last_error().a == -7 && decided_count == 0
              && planner.tasks().empty() && planner.records().empty());
}

HTN_TEST(Plan_TraceHandlerAborts_StopsTheSearchAndLeavesInputStateUnchanged) {
    PlanDomain d = htn_test::key_door();
    const auto snapshot = d.copy();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    int entries = 0;
    const auto traced = planner.trace_recorded().subscribe([&](const htn::PlanningTraceEntry& e) {
        ++entries;
        if (e.kind == htn::PlanningTraceKind::PrimitivePlanned) {
            planner.abort_plan(-1);
        }
    });
    const TaskRef roots[] = {d.task("escape")};
    HTN_CHECK(planner.plan(*d.state, roots) == Status::Callback && entries == 4 && d.state->content_equals(*snapshot));
}
