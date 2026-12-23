// #19: every test of the C# ExecutablePlanTests on the core's executable plan (tasks and records are
// indices of a test domain; `Throws<X>Exception` reads as the status), the case 7 walk-through at every
// cursor state, and the sharing and allocation cases.
#include <algorithm>
#include <string>
#include <utility>
#include <vector>

#include "allocation_counter.hpp"
#include "execution_support.hpp"
#include "htn/execution.hpp"
#include "planning_support.hpp"
#include "test_framework.hpp"

namespace {

using htn_test::execution_case;
using htn_test::ExecutionCase;
using htn_test::RecordSpec;
using htn_test::TaskSpec;

// Plan [walk, strike], records approach.walk [0,1), ensure_armed.already_armed [1,1), strike_target.strike [1,2)
// (conformance case 7).
ExecutionCase case_seven() {
    return execution_case({TaskSpec{"walk", {}, {}}, TaskSpec{"strike", {}, {}}},
                          {RecordSpec{"approach", "walk", 0, 1, 0, false, {}, {}},
                           RecordSpec{"ensure_armed", "already_armed", 1, 1, 0, false, {}, {}},
                           RecordSpec{"strike_target", "strike", 1, 2, 0, false, {}, {}}});
}

// Plan [walk_north, walk_south], records check_area.sweep [0,2) depth 1, patrol.night_shift [0,2) depth 0 (case 10).
ExecutionCase case_ten() {
    return execution_case({TaskSpec{"walk_north", {}, {}}, TaskSpec{"walk_south", {}, {}}},
                          {RecordSpec{"check_area", "sweep", 0, 2, 1, false, {}, {}},
                           RecordSpec{"patrol", "night_shift", 0, 2, 0, false, {}, {}}});
}

htn::ExecutablePlan advanced(const htn::ExecutablePlan& plan) {
    htn::ExecutablePlan out;
    htn::ErrorInfo error;
    plan.advance(out, error);
    return out;
}

htn::ExecutablePlan started(const htn::ExecutablePlan& plan) {
    htn::ExecutablePlan out;
    htn::ErrorInfo error;
    plan.start_current(out, error);
    return out;
}

std::vector<htn::RemainingDecomposition> remaining(const htn::ExecutablePlan& plan) {
    std::vector<htn::RemainingDecomposition> out;
    plan.remaining_records(out);
    return out;
}

std::vector<std::string> methods(const ExecutionCase& c, const htn::ExecutablePlan& plan) {
    std::vector<std::string> out;
    for (const htn::RemainingDecomposition& record : remaining(plan)) {
        out.push_back(c.method_id(record.method));
    }
    return out;
}

// "<method> [<start>,<end>) depth <depth> opened|closed": C# MethodDecomposition.ToString and its flag.
std::string describe(const ExecutionCase& c, const htn::RemainingDecomposition& record) {
    return c.method_id(record.method) + " [" + std::to_string(record.start) + "," + std::to_string(record.end)
           + ") depth " + std::to_string(record.depth) + (record.opened ? " opened" : " closed");
}

htn::RemainingDecomposition find(const ExecutionCase& c, const htn::ExecutablePlan& plan, const std::string& id) {
    for (const htn::RemainingDecomposition& record : remaining(plan)) {
        if (c.method_id(record.method) == id) {
            return record;
        }
    }
    return htn::RemainingDecomposition{};
}

}  // namespace

HTN_TEST(Empty_IsComplete_ReturnsTrue) { HTN_CHECK(htn::ExecutablePlan().is_complete()); }

HTN_TEST(Empty_Current_IsNull) { HTN_CHECK(htn::ExecutablePlan().current() == -1); }

HTN_TEST(Constructor_NewPlan_CursorIsZero) { HTN_CHECK(case_seven().plan().executed_count() == 0); }

HTN_TEST(Constructor_NewPlan_CurrentNotStarted) { HTN_CHECK(!case_seven().plan().current_started()); }

HTN_TEST(Constructor_SpanBeyondTasks_ThrowsArgumentOutOfRangeException) {
    const ExecutionCase c = case_seven();
    htn::ExecutablePlan out;
    htn::ErrorInfo error;
    // [walk] with strike_target.strike [1,2).
    const htn::Status status =
        htn::ExecutablePlan::make(*c.domain, {c.tasks[0]}, std::span(c.decompositions).subspan(2), out, error);
    HTN_CHECK(status == htn::Status::Argument && error.argument == htn::ArgumentKind::Decompositions && error.a == 0
              && error.message
                     == "Decomposition of method 'strike_target.strike' spans [1,2) outside a plan of 1 tasks.");
}

HTN_TEST(Advance_MovesCursorByOne) { HTN_CHECK(advanced(case_seven().plan()).executed_count() == 1); }

HTN_TEST(Advance_ResetsCurrentStarted) { HTN_CHECK(!advanced(started(case_seven().plan())).current_started()); }

HTN_TEST(Advance_LeavesReceiverUnchanged) {
    const ExecutionCase c = case_seven();
    const htn::ExecutablePlan plan = c.plan();
    advanced(plan);
    HTN_CHECK(plan.executed_count() == 0);
}

HTN_TEST(Advance_CompletePlan_ThrowsInvalidOperationException) {
    htn::ExecutablePlan out;
    htn::ErrorInfo error;
    HTN_CHECK(htn::ExecutablePlan().advance(out, error) == htn::Status::InvalidOperation
              && error.message == "The plan has no current task.");
}

HTN_TEST(StartCurrent_SetsCurrentStarted) { HTN_CHECK(started(case_seven().plan()).current_started()); }

HTN_TEST(StartCurrent_CompletePlan_ThrowsInvalidOperationException) {
    htn::ExecutablePlan out;
    htn::ErrorInfo error;
    HTN_CHECK(htn::ExecutablePlan().start_current(out, error) == htn::Status::InvalidOperation
              && error.message == "The plan has no current task.");
}

HTN_TEST(RemainingTasks_AfterAdvance_StartsAtCursor) {
    const ExecutionCase c = case_seven();
    const htn::ExecutablePlan plan = advanced(c.plan());
    HTN_CHECK(std::vector<int32_t>(plan.remaining_tasks().begin(), plan.remaining_tasks().end())
              == std::vector<int32_t>{c.tasks[1]});
}

HTN_TEST(RemainingDecompositions_SpanBeforeCursor_IsDropped) {
    const ExecutionCase c = case_seven();
    HTN_CHECK(methods(c, advanced(c.plan()))
              == (std::vector<std::string>{"ensure_armed.already_armed", "strike_target.strike"}));
}

HTN_TEST(RemainingDecompositions_EmptySpanAtCursor_IsKept) {
    const ExecutionCase c = case_seven();
    HTN_CHECK(describe(c, find(c, advanced(c.plan()), "ensure_armed.already_armed"))
              == "ensure_armed.already_armed [0,0) depth 0 closed");
}

HTN_TEST(RemainingDecompositions_EmptySpanAtCursor_IsNotOpened) {
    const ExecutionCase c = case_seven();
    HTN_CHECK(!find(c, started(advanced(c.plan())), "ensure_armed.already_armed").opened);
}

HTN_TEST(RemainingDecompositions_EmptySpanBeforeCursor_IsDropped) {
    const ExecutionCase c = case_seven();
    HTN_CHECK(remaining(advanced(advanced(c.plan()))).empty());
}

HTN_TEST(RemainingDecompositions_SpanStartingAtStartedCursor_IsOpened) {
    const ExecutionCase c = case_seven();
    HTN_CHECK(find(c, started(c.plan()), "approach.walk").opened);
}

HTN_TEST(RemainingDecompositions_SpanStartingAtUnstartedCursor_IsNotOpened) {
    const ExecutionCase c = case_seven();
    HTN_CHECK(!find(c, c.plan(), "approach.walk").opened);
}

HTN_TEST(RemainingDecompositions_SpanStartedBeforeCursor_IsOpened) {
    const ExecutionCase c = case_ten();
    const auto records = remaining(advanced(c.plan()));
    HTN_CHECK(std::all_of(records.begin(), records.end(), [](const auto& r) { return r.opened; }));
}

HTN_TEST(RemainingDecompositions_SpanStartingAfterCursor_IsNotOpened) {
    const ExecutionCase c = case_seven();
    HTN_CHECK(!find(c, started(c.plan()), "strike_target.strike").opened);
}

HTN_TEST(RemainingDecompositions_NestedSpans_RebasedToZero) {
    const ExecutionCase c = case_ten();
    std::vector<std::pair<int32_t, int32_t>> spans;
    for (const auto& record : remaining(advanced(c.plan()))) {
        spans.emplace_back(record.start, record.end);
    }
    HTN_CHECK(spans == (std::vector<std::pair<int32_t, int32_t>>{{0, 1}, {0, 1}}));
}

HTN_TEST(RemainingDecompositions_NestedSpans_BothOpened) {
    const ExecutionCase c = case_ten();
    const auto records = remaining(advanced(c.plan()));
    HTN_CHECK(std::count_if(records.begin(), records.end(), [](const auto& r) { return r.opened; }) == 2);
}

HTN_TEST(RemainingDecompositions_KeepsPlannerOrder) {
    const ExecutionCase c = case_ten();
    HTN_CHECK(methods(c, c.plan()) == (std::vector<std::string>{"check_area.sweep", "patrol.night_shift"}));
}

HTN_TEST(FromResult_CopiesTasksAndRecords) {
    htn::DomainBuilder b("Test", "test");
    b.compound("go", "go").method("go.now", "go.now").action("step", "step");
    htn_test::PlanDomain d(b);
    htn::Planner planner(*d.domain, htn::Planner::kDefaultDepth);
    const htn::TaskRef roots[] = {d.task("go")};
    planner.plan(*d.state, roots);
    htn::ExecutablePlan plan;
    htn::ErrorInfo error;
    HTN_CHECK(htn::ExecutablePlan::from_planner(planner, plan, error) == htn::Status::Ok);
    HTN_CHECK(
        plan.records().size() == 1 && plan.records()[0].method == planner.records()[0].method
        && plan.records()[0].start == 0 && plan.records()[0].end == 1
        && std::vector<int32_t>(plan.tasks().begin(), plan.tasks().end()) == planner.tasks()
        && std::vector<int32_t>(plan.candidates(plan.records()[0]).begin(), plan.candidates(plan.records()[0]).end())
               == std::vector<int32_t>(planner.candidates(planner.records()[0]).begin(),
                                       planner.candidates(planner.records()[0]).end()));
}

// The #19 rule 7 walk-through, every cursor state of case 7.
HTN_TEST(RemainingDecompositions_CaseSevenWalkThrough_MatchesRuleSeven) {
    const ExecutionCase c = case_seven();
    const auto text = [&c](const htn::ExecutablePlan& plan) {
        std::string out;
        for (const auto& record : remaining(plan)) {
            out += describe(c, record) + "; ";
        }
        return out;
    };
    const htn::ExecutablePlan zero = c.plan();
    HTN_CHECK(text(zero)
              == "approach.walk [0,1) depth 0 closed; ensure_armed.already_armed [1,1) depth 0 closed; "
                 "strike_target.strike [1,2) depth 0 closed; ");
    HTN_CHECK(text(started(zero))
              == "approach.walk [0,1) depth 0 opened; ensure_armed.already_armed [1,1) depth 0 closed; "
                 "strike_target.strike [1,2) depth 0 closed; ");
    const htn::ExecutablePlan one = advanced(started(zero));
    HTN_CHECK(text(one)
              == "ensure_armed.already_armed [0,0) depth 0 closed; strike_target.strike [0,1) depth 0 closed; ");
    HTN_CHECK(text(started(one))
              == "ensure_armed.already_armed [0,0) depth 0 closed; strike_target.strike [0,1) depth 0 opened; ");
    const htn::ExecutablePlan two = advanced(started(one));
    HTN_CHECK(text(two).empty() && two.is_complete() && two.current() == -1);
}

HTN_TEST(Advance_LargePlan_SharesTaskArray) {
    htn::DomainBuilder b("Test", "test");
    b.compound("go", "go").method("go.now", "go.now").action("step", "step");
    htn_test::PlanDomain d(b);
    const int32_t step = d.domain->find_primitive("step");
    htn::ExecutablePlan plan;
    htn::ErrorInfo error;
    htn::ExecutablePlan::make(*d.domain, std::vector<int32_t>(10000, step), std::vector<htn::Decomposition>{}, {}, plan,
                              error);
    const htn::ExecutablePlan next = advanced(plan);
    HTN_CHECK(next.shares_data(plan) && next.tasks().data() == plan.tasks().data()
              && next.remaining_tasks().data() == plan.tasks().data() + 1);
}

HTN_TEST(Advance_WarmedUp_DoesNotAllocate) {
    const ExecutionCase c = case_seven();
    htn::ExecutablePlan plan = c.plan();
    std::vector<htn::RemainingDecomposition> records;
    plan.remaining_records(records);
    htn::ErrorInfo error;
    const int64_t before = htn_test::allocation_count();
    htn::ExecutablePlan next;
    plan.start_current(next, error);
    next.advance(next, error);
    next.remaining_records(records);
    HTN_CHECK(htn_test::allocation_count() == before && next.executed_count() == 1);
}

HTN_TEST(Constructor_UnknownTask_ReturnsArgument) {
    const ExecutionCase c = case_seven();
    htn::ExecutablePlan out;
    htn::ErrorInfo error;
    HTN_CHECK(htn::ExecutablePlan::make(*c.domain, {99}, std::span<const htn::MethodDecomposition>(), out, error)
                  == htn::Status::Argument
              && error.message.empty());
}
