// The planner of ABI 6 through the C ABI: a strategy per planner, records with candidates and failed
// counts, the simulated state, event subscriptions with their payload views and abort, unknown roots, and
// the cost recorder.
#include <cstring>
#include <string>
#include <vector>

#include "allocation_counter.hpp"
#include "htn/htn.h"
#include "test_framework.hpp"

namespace {

// Conformance case 9's compound: gather.water [use_bucket (has_bucket = true)], gather.berries
// [pick_berries], gather.wood [chop], gather.stone [mine], and a state of the domain without a bucket.
struct GatherDomain {
    htn_domain* domain = nullptr;
    htn_state* state = nullptr;
    int32_t has_bucket = -1;
    int32_t gather = -1;

    GatherDomain() {
        htn_builder* builder = htn_builder_create("Test", "test");
        htn_builder_intern_key(builder, "has_bucket", &has_bucket);
        htn_condition condition{};
        condition.key = has_bucket;
        condition.op = HTN_COND_EQUAL;
        condition.expected.kind = HTN_KIND_BOOL;
        condition.expected.u.i = 1;
        int32_t bucket = -1;
        htn_builder_new_constraint(builder, "has_bucket is True", &condition, 1, &bucket);
        int32_t compound = -1;
        htn_builder_compound(builder, "gather", "gather", &compound);
        const char* names[] = {"water", "berries", "wood", "stone"};
        const char* actions[] = {"use_bucket", "pick_berries", "chop", "mine"};
        for (int i = 0; i < 4; ++i) {
            int32_t method = -1;
            int32_t primitive = -1;
            htn_builder_method(builder, compound, names[i], (std::string("gather.") + names[i]).c_str(), &method);
            htn_builder_action(builder, method, actions[i], actions[i], &primitive);
            if (i == 0) {
                htn_builder_primitive_condition(builder, primitive, bucket);
            }
        }
        htn_builder_build(builder, &domain);
        htn_builder_destroy(builder);
        state = htn_state_create(domain);
        htn_value no{};
        no.kind = HTN_KIND_BOOL;
        htn_state_set(state, has_bucket, &no);
        htn_domain_find_compound(domain, "gather", &gather);
    }

    GatherDomain(const GatherDomain&) = delete;
    GatherDomain& operator=(const GatherDomain&) = delete;

    ~GatherDomain() {
        htn_state_destroy(state);
        htn_domain_destroy(domain);
    }

    std::string method_id(int32_t method) const {
        char buffer[64];
        int32_t length = 0;
        return htn_method_id_utf8(domain, method, buffer, 64, &length) == HTN_OK
                   ? std::string(buffer, static_cast<std::size_t>(length))
                   : "null";
    }

    std::string ids(const int32_t* methods, int32_t count) const {
        std::string out;
        for (int32_t i = 0; i < count; ++i) {
            out += (i == 0 ? "" : ",") + method_id(methods[i]);
        }
        return out;
    }

    int32_t plan(htn_planner* planner, void* context = nullptr) const {
        const htn_task_ref roots[] = {{HTN_TASK_COMPOUND, gather}};
        return htn_plan(planner, state, roots, 1, context);
    }
};

// What the event handler saw: one line per event.
struct Seen {
    const GatherDomain* d = nullptr;
    std::vector<std::string> lines;
    int32_t result = 0;
    int32_t abort_kind = -1;
    void* context = nullptr;
};

int32_t record_event(int32_t kind, const void* payload, void* user, void* context) {
    Seen& seen = *static_cast<Seen*>(user);
    seen.context = context;
    std::string line;
    if (kind == HTN_EVENT_PLAN_BUILT) {
        const auto& stats = *static_cast<const htn_planning_stats*>(payload);
        line = "built feasible=" + seen.d->ids(stats.feasible_methods, stats.feasible_count) + " tried="
               + seen.d->ids(stats.tried_methods, stats.tried_count) + " backtracks=" + std::to_string(stats.backtracks)
               + " depth=" + std::to_string(stats.max_depth) + (stats.duration_ticks >= 0 ? "" : " negative");
    } else if (kind == HTN_EVENT_PLAN_DECIDED) {
        const auto& decision = *static_cast<const htn_plan_decision*>(payload);
        line = "decided";
        for (int32_t i = 0; i < decision.record_count; ++i) {
            const htn_record& r = decision.records[i];
            line += " " + seen.d->method_id(r.method)
                    + " candidates=" + seen.d->ids(decision.candidates + r.candidate_start, r.candidate_count)
                    + " failed=" + seen.d->ids(decision.candidates + r.candidate_start, r.failed_count);
        }
    } else {
        const auto& entry = *static_cast<const htn_trace_entry*>(payload);
        line = "trace " + std::to_string(entry.kind) + " depth=" + std::to_string(entry.depth);
        if (entry.kind == HTN_TRACE_COMPOUND_EXPANDED) {
            line += " feasible=" + seen.d->ids(entry.feasible, entry.feasible_count)
                    + " offered=" + seen.d->ids(entry.offered, entry.offered_count)
                    + " infeasible=" + std::to_string(entry.infeasible_count);
        }
        if (entry.kind == HTN_TRACE_PRIMITIVE_REJECTED) {
            htn_value actual{};
            const int32_t found = htn_state_get(entry.state, entry.conditions[0].key, &actual);
            line += " failed=" + std::to_string(entry.condition_count)
                    + " key=" + std::to_string(entry.conditions[0].key)
                    + " actual=" + std::to_string(entry.conditions[0].actual.u.i) + " live=" + std::to_string(found);
        }
        if (entry.kind == HTN_TRACE_METHOD_FAILED || entry.kind == HTN_TRACE_METHOD_APPLIED) {
            line += " method=" + seen.d->method_id(entry.method);
        }
    }
    seen.lines.push_back(line);
    return kind == seen.abort_kind ? seen.result : 0;
}

int32_t nothing(int32_t, const void*, void*, void*) { return 0; }

int32_t reverse_order(const htn_domain*, const htn_state*, int32_t, const int32_t* feasible, int32_t count, int32_t,
                      int32_t* out_order, void*, void*) {
    for (int32_t i = 0; i < count; ++i) {
        out_order[i] = feasible[count - 1 - i];
    }
    return count;
}

int32_t drop_first(const htn_domain*, const htn_state*, int32_t, const int32_t* feasible, int32_t count, int32_t,
                   int32_t* out_order, void*, void*) {
    for (int32_t i = 1; i < count; ++i) {
        out_order[i - 1] = feasible[i];
    }
    return count - 1;
}

std::string planner_message(const htn_planner* planner) {
    char buffer[512];
    int32_t length = 0;
    return htn_planner_last_error_message(planner, buffer, 512, &length) == HTN_OK
               ? std::string(buffer, static_cast<std::size_t>(length))
               : "<error>";
}

}  // namespace

HTN_TEST(Capi_AbiVersion_IsSix) { HTN_CHECK(htn_abi_version() == 6 && HTN_ABI_VERSION == 6); }

HTN_TEST(Capi_PlannerWithStrategy_RecordsCandidatesAndFailed) {
    GatherDomain d;
    htn_strategy* strategy = htn_strategy_create_callback("ReverseStrategy", reverse_order, nullptr);
    htn_planner* planner = htn_planner_create(d.domain, strategy, 64);
    const int32_t status = d.plan(planner);
    htn_record records[4];
    int32_t count = 0;
    htn_planner_records(planner, records, 4, &count);
    int32_t candidates[8];
    int32_t candidate_count = 0;
    htn_planner_candidates(planner, candidates, 8, &candidate_count);
    const htn_record& r = records[0];
    HTN_CHECK(status == HTN_OK && count == 1 && d.method_id(r.method) == "gather.stone"
              && d.ids(candidates + r.candidate_start, r.candidate_count)
                     == "gather.stone,gather.wood,gather.berries,gather.water"
              && r.failed_count == 0 && candidate_count == 4);
    htn_planner_destroy(planner);
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_Candidates_SmallBuffer_ReturnsCapacityWithTheCount) {
    GatherDomain d;
    htn_planner* planner = htn_planner_create(d.domain, nullptr, 64);
    d.plan(planner);
    int32_t one[1];
    int32_t count = 0;
    HTN_CHECK(htn_planner_candidates(planner, one, 1, &count) == HTN_ERR_CAPACITY && count == 4);
    htn_planner_destroy(planner);
}

HTN_TEST(Capi_PlannerState_HoldsTheSimulatedState) {
    GatherDomain d;
    htn_planner* planner = htn_planner_create(d.domain, nullptr, 64);
    d.plan(planner);
    htn_value value{};
    HTN_CHECK(htn_state_get(htn_planner_state(planner), d.has_bucket, &value) == 1 && value.u.i == 0
              && htn_planner_state(nullptr) == nullptr);
    htn_planner_destroy(planner);
}

HTN_TEST(Capi_CallbackStrategyDropsMethod_ReturnsMethodOrdering) {
    GatherDomain d;
    htn_strategy* strategy = htn_strategy_create_callback("DropFirstStrategy", drop_first, nullptr);
    htn_planner* planner = htn_planner_create(d.domain, strategy, 64);
    htn_error error{};
    const int32_t status = d.plan(planner);
    htn_planner_last_error(planner, &error);
    HTN_CHECK(status == HTN_ERR_METHOD_ORDERING && error.element_kind == HTN_ELEMENT_COMPOUND &&
              planner_message(planner) ==
                  "Strategy DropFirstStrategy returned an invalid order for task 'gather': expected a permutation of "
                  "[gather.water, gather.berries, gather.wood, gather.stone], got [gather.berries, gather.wood, "
                  "gather.stone].");
    htn_planner_destroy(planner);
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_Subscriptions_ReceiveTheEventsInOrder) {
    GatherDomain d;
    htn_planner* planner = htn_planner_create(d.domain, nullptr, 64);
    Seen seen;
    seen.d = &d;
    int64_t ids[3] = {0, 0, 0};
    htn_planner_subscribe(planner, HTN_EVENT_PLAN_DECIDED, record_event, &seen, &ids[0]);
    htn_planner_subscribe(planner, HTN_EVENT_PLAN_BUILT, record_event, &seen, &ids[1]);
    htn_planner_subscribe(planner, HTN_EVENT_TRACE_RECORDED, record_event, &seen, &ids[2]);
    int context = 0;
    d.plan(planner, &context);
    HTN_CHECK(seen.lines
                  == (std::vector<std::string>{
                      "trace 0 depth=0",
                      "trace 1 depth=0 feasible=gather.water,gather.berries,gather.wood,gather.stone "
                      "offered=gather.water,gather.berries,gather.wood,gather.stone infeasible=0",
                      "trace 5 depth=1 failed=1 key=0 actual=0 live=1",
                      "trace 3 depth=0 method=gather.water",
                      "trace 4 depth=1",
                      "trace 2 depth=0 method=gather.berries",
                      "built feasible=gather.water,gather.berries,gather.wood,gather.stone "
                      "tried=gather.water,gather.berries backtracks=1 depth=0",
                      "decided gather.berries candidates=gather.water,gather.berries,gather.wood,gather.stone "
                      "failed=gather.water",
                  })
              && seen.context == &context && ids[0] > 0 && ids[1] != ids[0] && ids[2] != ids[1]);
    htn_planner_destroy(planner);
}

HTN_TEST(Capi_Unsubscribe_StopsTheEvent) {
    GatherDomain d;
    htn_planner* planner = htn_planner_create(d.domain, nullptr, 64);
    Seen seen;
    seen.d = &d;
    int64_t id = 0;
    htn_planner_subscribe(planner, HTN_EVENT_PLAN_BUILT, record_event, &seen, &id);
    HTN_CHECK(htn_planner_unsubscribe(planner, id) == HTN_OK && htn_planner_unsubscribe(planner, id) == HTN_OK);
    d.plan(planner);
    HTN_CHECK(seen.lines.empty());
    htn_planner_destroy(planner);
}

HTN_TEST(Capi_Subscribe_InvalidArguments_AreArgument) {
    GatherDomain d;
    htn_planner* planner = htn_planner_create(d.domain, nullptr, 64);
    int64_t id = 0;
    HTN_CHECK(htn_planner_subscribe(planner, 3, nothing, nullptr, &id) == HTN_ERR_ARGUMENT
              && htn_planner_subscribe(planner, HTN_EVENT_PLAN_BUILT, nullptr, nullptr, &id) == HTN_ERR_ARGUMENT
              && htn_planner_subscribe(nullptr, HTN_EVENT_PLAN_BUILT, nothing, nullptr, &id) == HTN_ERR_ARGUMENT
              && htn_planner_subscribe(planner, HTN_EVENT_PLAN_BUILT, nothing, nullptr, nullptr) == HTN_ERR_ARGUMENT);
    htn_planner_destroy(planner);
}

HTN_TEST(Capi_HandlerReturningNegative_AbortsWithCallback) {
    GatherDomain d;
    htn_planner* planner = htn_planner_create(d.domain, nullptr, 64);
    Seen seen;
    seen.d = &d;
    seen.abort_kind = HTN_EVENT_PLAN_BUILT;
    seen.result = -9;
    int64_t ids[2];
    htn_planner_subscribe(planner, HTN_EVENT_PLAN_BUILT, record_event, &seen, &ids[0]);
    htn_planner_subscribe(planner, HTN_EVENT_PLAN_DECIDED, record_event, &seen, &ids[1]);
    htn_error error{};
    const int32_t status = d.plan(planner);
    htn_planner_last_error(planner, &error);
    int32_t count = -1;
    htn_planner_tasks(planner, nullptr, 0, &count);
    HTN_CHECK(status == HTN_ERR_CALLBACK && error.a == -9 && seen.lines.size() == 1 && count == 0);
    htn_planner_destroy(planner);
}

HTN_TEST(Capi_UnknownRoot_ReturnsUnknownTaskTypeAtItsPosition) {
    GatherDomain d;
    htn_planner* planner = htn_planner_create(d.domain, nullptr, 64);
    const htn_task_ref roots[] = {{HTN_TASK_COMPOUND, d.gather}, {HTN_TASK_PRIMITIVE, -1}};
    HTN_CHECK(htn_plan(planner, d.state, roots, 2, nullptr) == HTN_ERR_UNKNOWN_TASK_TYPE
              && htn_planner_planned_roots(planner) == 1);
    htn_planner_destroy(planner);
}

HTN_TEST(Capi_PlanWithSubscribers_DoesNotAllocateAfterWarmUp) {
    GatherDomain d;
    htn_planner* planner = htn_planner_create(d.domain, nullptr, 64);
    int64_t ids[3];
    htn_planner_subscribe(planner, HTN_EVENT_PLAN_BUILT, nothing, nullptr, &ids[0]);
    htn_planner_subscribe(planner, HTN_EVENT_PLAN_DECIDED, nothing, nullptr, &ids[1]);
    htn_planner_subscribe(planner, HTN_EVENT_TRACE_RECORDED, nothing, nullptr, &ids[2]);
    d.plan(planner);
    const int64_t before = htn_test::allocation_count();
    for (int i = 0; i < 100; ++i) {
        d.plan(planner);
    }
    HTN_CHECK(htn_test::allocation_count() == before);
    htn_planner_destroy(planner);
}

HTN_TEST(Capi_CostRecorder_SumsAttachedPlanners) {
    GatherDomain d;
    htn_planner* first = htn_planner_create(d.domain, nullptr, 64);
    htn_planner* second = htn_planner_create(d.domain, nullptr, 64);
    htn_cost_recorder* recorder = htn_cost_recorder_create();
    int64_t a = 0;
    int64_t b = 0;
    htn_cost_recorder_attach(recorder, first, &a);
    htn_cost_recorder_attach(recorder, second, &b);
    d.plan(first);
    d.plan(second);
    htn_cost_recorder_detach(recorder, b);
    d.plan(second);
    htn_planning_cost cost{};
    htn_cost_recorder_snapshot(recorder, &cost);
    HTN_CHECK(cost.plans_built == 2 && cost.replans == 1 && cost.feasible_methods == 8 && cost.tried_methods == 4
              && cost.backtracks == 2 && cost.max_depth == 0 && cost.decisions == 2 && cost.total_duration_ticks >= 0);
    htn_cost_recorder_reset(recorder);
    htn_cost_recorder_snapshot(recorder, &cost);
    HTN_CHECK(cost.plans_built == 0);
    htn_planner_destroy(second);
    d.plan(first);
    htn_cost_recorder_snapshot(recorder, &cost);
    HTN_CHECK(cost.plans_built == 1);
    htn_cost_recorder_destroy(recorder);
    d.plan(first);
    htn_planner_destroy(first);
}

HTN_TEST(Capi_PlanningCostText_IsTheCSharpText) {
    htn_planning_cost cost{1200, 3, 0, 7, 4, 0, 1, 2, 0};
    char buffer[256];
    int32_t length = 0;
    HTN_CHECK(htn_planning_cost_text_utf8(&cost, buffer, 256, &length) == HTN_OK &&
              std::string(buffer, static_cast<std::size_t>(length)) ==
                  "Planning: 3 plans (2 replans), 4 of 7 feasible methods tried, 0 backtracks, depth 1, 2 decisions, "
                  "0.12 ms");
}
