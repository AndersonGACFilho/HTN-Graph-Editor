// #18: every test of the C# PlanningTraceTests: trace entries in search order with their payloads.
#include <string>
#include <vector>

#include "htn/planner.hpp"
#include "planning_support.hpp"
#include "test_framework.hpp"

using htn::Planner;
using htn::PlanningTraceKind;
using htn::TaskRef;
using htn_test::PlanDomain;

namespace {

const char* kind_name(PlanningTraceKind kind) {
    switch (kind) {
        case PlanningTraceKind::RootStarted: return "RootStarted";
        case PlanningTraceKind::CompoundExpanded: return "CompoundExpanded";
        case PlanningTraceKind::MethodApplied: return "MethodApplied";
        case PlanningTraceKind::MethodFailed: return "MethodFailed";
        case PlanningTraceKind::PrimitivePlanned: return "PrimitivePlanned";
        case PlanningTraceKind::PrimitiveRejected: return "PrimitiveRejected";
        case PlanningTraceKind::DepthLimitReached: return "DepthLimitReached";
        case PlanningTraceKind::RootUnplanned: return "RootUnplanned";
    }
    return "?";
}

// An entry copied out of the view: kind, task ID, method ID, span, and for each infeasible method or the
// rejected primitive the keys of its failed conditions.
struct Entry {
    PlanningTraceKind kind;
    std::string task;
    std::string method;
    int32_t start;
    int32_t end;
    std::vector<std::string> infeasible;
    std::vector<std::string> failed_keys;
};

std::vector<Entry> trace(PlanDomain& d, std::span<const TaskRef> roots, int32_t max_depth = Planner::kDefaultDepth) {
    Planner planner(*d.domain, max_depth);
    std::vector<Entry> entries;
    const htn::Domain& domain = *d.domain;
    const auto subscription = planner.trace_recorded().subscribe([&](const htn::PlanningTraceEntry& e) {
        Entry entry{e.kind,
                    e.task.index < 0 ? "?" : domain.task_id(e.task),
                    e.method < 0 ? "" : domain.method(e.method).id,
                    e.start,
                    e.end,
                    {},
                    {}};
        auto key_of = [&](const htn::Unsatisfied& u) {
            const htn::Condition& c =
                domain.constraints().at(u.constraint).conditions()[static_cast<std::size_t>(u.condition)];
            return std::string(domain.symbols().keys.text(c.key));
        };
        for (const htn::InfeasibleMethod& m : e.infeasible) {
            std::string text = domain.method(m.method).id + ":";
            for (int32_t i = 0; i < m.condition_count; ++i) {
                text += " " + key_of(e.conditions[static_cast<std::size_t>(m.conditions_start + i)]);
            }
            entry.infeasible.push_back(text);
        }
        if (e.kind == PlanningTraceKind::PrimitiveRejected) {
            for (const htn::Unsatisfied& u : e.conditions) {
                entry.failed_keys.push_back(key_of(u));
            }
        }
        entries.push_back(entry);
    });
    planner.plan(*d.state, roots);
    return entries;
}

std::vector<Entry> trace_key_door() {
    PlanDomain d = htn_test::key_door();
    const TaskRef roots[] = {d.task("escape")};
    return trace(d, roots);
}

std::vector<Entry> trace_blocked() {
    PlanDomain d = htn_test::blocked();
    const TaskRef roots[] = {d.task("door")};
    return trace(d, roots);
}

int count(const std::vector<Entry>& entries, PlanningTraceKind kind) {
    int n = 0;
    for (const Entry& e : entries) {
        n += e.kind == kind ? 1 : 0;
    }
    return n;
}

}  // namespace

HTN_TEST(Plan_KeyDoorDomain_FirstEntryIsRootStarted) {
    const std::vector<Entry> entries = trace_key_door();
    HTN_CHECK(!entries.empty() && entries.front().kind == PlanningTraceKind::RootStarted);
}

HTN_TEST(Plan_KeyDoorDomain_TraceKindsInSearchOrder) {
    std::vector<std::string> kinds;
    for (const Entry& e : trace_key_door()) {
        kinds.push_back(std::string(kind_name(e.kind)) + " " + e.task);
    }
    HTN_CHECK(kinds
              == (std::vector<std::string>{
                  "RootStarted escape",
                  "CompoundExpanded escape",
                  "CompoundExpanded ensure_has_key",
                  "PrimitivePlanned go_to_key",
                  "PrimitivePlanned pickup_key",
                  "MethodApplied ensure_has_key",
                  "CompoundExpanded ensure_door_open",
                  "PrimitivePlanned go_to_door",
                  "PrimitivePlanned open_door",
                  "MethodApplied ensure_door_open",
                  "PrimitivePlanned go_to_goal",
                  "MethodApplied escape",
              }));
}

HTN_TEST(Plan_InfeasibleMethod_ExpandedEntryListsFailedConditions) {
    for (const Entry& e : trace_key_door()) {
        if (e.kind == PlanningTraceKind::CompoundExpanded && e.task == "ensure_has_key") {
            HTN_CHECK(e.infeasible == std::vector<std::string>{"ensure_has_key.already_has_key: has_key"});
            return;
        }
    }
    HTN_CHECK(false);
}

HTN_TEST(Plan_RejectedPrimitive_EntryListsFailedPreconditions) {
    const std::vector<Entry> entries = trace_blocked();
    HTN_CHECK(count(entries, PlanningTraceKind::PrimitiveRejected) == 1);
    for (const Entry& e : entries) {
        if (e.kind == PlanningTraceKind::PrimitiveRejected) {
            HTN_CHECK(e.failed_keys == std::vector<std::string>{"open"});
        }
    }
}

HTN_TEST(Plan_FailedMethod_RaisesMethodFailed) {
    const std::vector<Entry> entries = trace_blocked();
    HTN_CHECK(count(entries, PlanningTraceKind::MethodFailed) == 1);
    for (const Entry& e : entries) {
        if (e.kind == PlanningTraceKind::MethodFailed) {
            HTN_CHECK(e.method == "door.push");
        }
    }
}

HTN_TEST(Plan_AppliedMethod_EntryCarriesSpan) {
    const Entry applied = trace_key_door().back();
    HTN_CHECK(applied.kind == PlanningTraceKind::MethodApplied && applied.start == 0 && applied.end == 5);
}

HTN_TEST(Plan_DepthLimit_RaisesDepthLimitReached) {
    PlanDomain d = htn_test::loop();
    const TaskRef roots[] = {d.task("loop")};
    HTN_CHECK(count(trace(d, roots, 2), PlanningTraceKind::DepthLimitReached) == 1);
}

HTN_TEST(Plan_RootFails_RaisesRootUnplannedOnce) {
    PlanDomain d = htn_test::blocked();
    const TaskRef roots[] = {d.task("door"), d.task("door")};
    HTN_CHECK(count(trace(d, roots), PlanningTraceKind::RootUnplanned) == 1);
}

HTN_TEST(Plan_UnknownRoot_RaisesRootStartedBeforeFailing) {
    PlanDomain d = htn_test::loop();
    const TaskRef roots[] = {d.task("step"), TaskRef{}};
    const std::vector<Entry> entries = trace(d, roots);
    HTN_CHECK(entries.size() == 3 && entries[2].kind == PlanningTraceKind::RootStarted && entries[2].task == "?");
}
