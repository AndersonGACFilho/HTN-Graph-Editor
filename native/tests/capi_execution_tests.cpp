// The executable plan and plan validation of ABI 7 through the C ABI: plans from a planner or from caller
// lists, the cursor, remaining records with their opened flags, validation into a reused handle with the
// violation, its conditions, keys and state, errors, and allocation.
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

// Conformance case 3 through the builder: reach_exit.safe_route (precondition and invariant
// route_is_dangerous) [take_detour (walked = true), cross_detour (has_key)], and a state where both hold.
struct SafeRoute {
    htn_domain* domain = nullptr;
    htn_state* state = nullptr;
    int32_t dangerous = -1;
    int32_t has_key = -1;
    int32_t walked = -1;
    int32_t reach_exit = -1;
    int32_t safe_route = -1;
    int32_t take_detour = -1;
    int32_t cross_detour = -1;

    SafeRoute() {
        htn_builder* builder = htn_builder_create("Test", "test");
        htn_builder_intern_key(builder, "route_is_dangerous", &dangerous);
        htn_builder_intern_key(builder, "has_key", &has_key);
        htn_builder_intern_key(builder, "walked", &walked);
        htn_condition condition{};
        condition.key = dangerous;
        condition.op = HTN_COND_EQUAL;
        condition.expected = boolean(true);
        int32_t danger = -1;
        htn_builder_new_constraint(builder, "route_is_dangerous is True", &condition, 1, &danger);
        condition.key = has_key;
        int32_t key = -1;
        htn_builder_new_constraint(builder, "has_key is True", &condition, 1, &key);
        htn_effect effect{};
        effect.key = walked;
        effect.op = HTN_EFFECT_SET;
        effect.operand = boolean(true);
        int32_t walk = -1;
        htn_builder_new_effect_set(builder, "Set walked", HTN_EFFECT_TYPE_PLAN_ONLY, &effect, 1, &walk);
        int32_t compound = -1;
        int32_t method = -1;
        int32_t primitive = -1;
        htn_builder_compound(builder, "reach_exit", "reach_exit", &compound);
        htn_builder_method(builder, compound, "safe_route", "reach_exit.safe_route", &method);
        htn_builder_condition(builder, method, danger);
        htn_builder_invariant(builder, method, danger);
        htn_builder_action(builder, method, "take_detour", "take_detour", &primitive);
        htn_builder_effect(builder, primitive, walk);
        htn_builder_action(builder, method, "cross_detour", "cross_detour", &primitive);
        htn_builder_primitive_condition(builder, primitive, key);
        htn_builder_build(builder, &domain);
        htn_builder_destroy(builder);
        htn_domain_find_compound(domain, "reach_exit", &reach_exit);
        htn_domain_find_method(domain, "reach_exit.safe_route", &safe_route);
        htn_domain_find_primitive(domain, "take_detour", &take_detour);
        htn_domain_find_primitive(domain, "cross_detour", &cross_detour);
        state = htn_state_create(domain);
        set(dangerous, true);
        set(has_key, true);
    }

    SafeRoute(const SafeRoute&) = delete;
    SafeRoute& operator=(const SafeRoute&) = delete;

    ~SafeRoute() {
        htn_state_destroy(state);
        htn_domain_destroy(domain);
    }

    void set(int32_t key, bool value) const {
        const htn_value written = boolean(value);
        htn_state_set(state, key, &written);
    }

    // A plan of the domain from a planner, at cursor 0.
    htn_executable_plan* planned() const {
        htn_planner* planner = htn_planner_create(domain, nullptr, 64);
        const htn_task_ref roots[] = {{HTN_TASK_COMPOUND, reach_exit}};
        htn_plan(planner, state, roots, 1, nullptr);
        htn_executable_plan* plan = htn_executable_plan_create(domain);
        htn_executable_plan_assign_planner(plan, planner);
        htn_planner_destroy(planner);
        return plan;
    }
};

std::string plan_message(const htn_executable_plan* plan) {
    char buffer[256];
    int32_t length = 0;
    return htn_executable_plan_last_error_message(plan, buffer, 256, &length) == HTN_OK
               ? std::string(buffer, static_cast<std::size_t>(length))
               : "<error>";
}

std::string validation_message(const htn_validation* validation) {
    char buffer[256];
    int32_t length = 0;
    return htn_validation_last_error_message(validation, buffer, 256, &length) == HTN_OK
               ? std::string(buffer, static_cast<std::size_t>(length))
               : "<error>";
}

}  // namespace

HTN_TEST(Capi_AbiVersion_IsSeven) { HTN_CHECK(htn_abi_version() == 7 && HTN_ABI_VERSION == 7); }

HTN_TEST(Capi_PlanFromPlanner_CopiesTasksRecordsAndCandidates) {
    SafeRoute d;
    htn_executable_plan* plan = d.planned();
    htn_plan_cursor cursor{};
    int32_t tasks[4];
    htn_record records[2];
    int32_t candidates[2];
    int32_t task_count = 0;
    int32_t record_count = 0;
    int32_t candidate_count = 0;
    HTN_CHECK(htn_executable_plan_cursor(plan, &cursor) == HTN_OK && cursor.task_count == 2 && cursor.record_count == 1
              && cursor.candidate_count == 1 && cursor.executed_count == 0 && cursor.current == d.take_detour
              && cursor.current_started == 0);
    HTN_CHECK(htn_executable_plan_tasks(plan, tasks, 4, &task_count) == HTN_OK && task_count == 2
              && tasks[0] == d.take_detour && tasks[1] == d.cross_detour);
    HTN_CHECK(htn_executable_plan_records(plan, records, 2, &record_count) == HTN_OK && record_count == 1
              && records[0].method == d.safe_route && records[0].compound == d.reach_exit && records[0].start == 0
              && records[0].end == 2 && records[0].candidate_count == 1 && records[0].failed_count == 0);
    HTN_CHECK(htn_executable_plan_candidates(plan, candidates, 2, &candidate_count) == HTN_OK && candidate_count == 1
              && candidates[0] == d.safe_route);
    htn_executable_plan_destroy(plan);
}

HTN_TEST(Capi_PlanCursor_StartsAndAdvancesUntilComplete) {
    SafeRoute d;
    htn_executable_plan* plan = d.planned();
    htn_plan_cursor cursor{};
    const bool started = htn_executable_plan_start_current(plan) == HTN_OK
                         && htn_executable_plan_cursor(plan, &cursor) == HTN_OK && cursor.current_started == 1;
    const bool moved = htn_executable_plan_advance(plan) == HTN_OK
                       && htn_executable_plan_cursor(plan, &cursor) == HTN_OK && cursor.executed_count == 1
                       && cursor.current_started == 0 && cursor.current == d.cross_detour;
    htn_executable_plan_advance(plan);
    htn_executable_plan_cursor(plan, &cursor);
    const bool complete = cursor.executed_count == 2 && cursor.current == -1;
    HTN_CHECK(started && moved && complete);
    HTN_CHECK(htn_executable_plan_advance(plan) == HTN_ERR_INVALID_OPERATION
              && plan_message(plan) == "The plan has no current task."
              && htn_executable_plan_start_current(plan) == HTN_ERR_INVALID_OPERATION);
    htn_executable_plan_destroy(plan);
}

HTN_TEST(Capi_PlanCopy_KeepsItsOwnCursor) {
    SafeRoute d;
    htn_executable_plan* plan = d.planned();
    htn_executable_plan* copy = htn_executable_plan_copy(plan);
    htn_executable_plan_advance(copy);
    htn_plan_cursor original{};
    htn_plan_cursor moved{};
    htn_executable_plan_cursor(plan, &original);
    htn_executable_plan_cursor(copy, &moved);
    HTN_CHECK(original.executed_count == 0 && moved.executed_count == 1 && moved.task_count == 2);
    htn_executable_plan_destroy(plan);
    htn_executable_plan_destroy(copy);
}

HTN_TEST(Capi_RemainingRecords_AreRebasedAndFlagged) {
    SafeRoute d;
    htn_executable_plan* plan = d.planned();
    htn_record records[1];
    int32_t opened[1] = {-1};
    int32_t count = 0;
    htn_executable_plan_start_current(plan);
    htn_executable_plan_advance(plan);
    HTN_CHECK(htn_executable_plan_remaining_records(plan, records, opened, 1, &count) == HTN_OK && count == 1
              && records[0].start == 0 && records[0].end == 1 && records[0].method == d.safe_route && opened[0] == 1);
    HTN_CHECK(htn_executable_plan_remaining_records(plan, records, opened, 0, &count) == HTN_ERR_CAPACITY
              && count == 1);
    htn_record absolute{};
    absolute.start = 0;
    absolute.end = 2;
    int32_t is_opened = -1;
    HTN_CHECK(htn_executable_plan_is_opened(plan, &absolute, &is_opened) == HTN_OK && is_opened == 1);
    htn_executable_plan_destroy(plan);
}

HTN_TEST(Capi_PlanAssign_SpanBeyondTasks_ReportsTheCSharpMessage) {
    SafeRoute d;
    htn_executable_plan* plan = htn_executable_plan_create(d.domain);
    const int32_t tasks[] = {d.take_detour};
    const int32_t candidates[] = {d.safe_route};
    const htn_record records[] = {{d.safe_route, d.reach_exit, 0, 2, 0, 0, 1, 0}};
    htn_error error{};
    HTN_CHECK(htn_executable_plan_assign(plan, tasks, 1, records, 1, candidates, 1) == HTN_ERR_ARGUMENT
              && htn_executable_plan_last_error(plan, &error) == HTN_OK && error.argument == HTN_ARG_DECOMPOSITIONS
              && plan_message(plan)
                     == "Decomposition of method 'reach_exit.safe_route' spans [0,2) outside a plan of 1 tasks.");
    htn_plan_cursor cursor{};
    htn_executable_plan_cursor(plan, &cursor);
    HTN_CHECK(cursor.task_count == 0 && cursor.current == -1);
    htn_executable_plan_destroy(plan);
}

HTN_TEST(Capi_ValidatePlan_OpenedMethodInvariantFails_ReportsTheViolation) {
    SafeRoute d;
    htn_executable_plan* plan = d.planned();
    htn_executable_plan_start_current(plan);
    htn_validation* validation = htn_validation_create(d.domain);
    d.set(d.dangerous, false);
    htn_violation violation{};
    htn_unsatisfied conditions[2];
    int32_t keys[2];
    int32_t condition_count = 0;
    int32_t key_count = 0;
    HTN_CHECK(htn_validate_plan(validation, plan, d.state, nullptr) == HTN_OK
              && htn_validation_violation(validation, &violation) == 1
              && violation.kind == HTN_VIOLATION_UNJUSTIFIED_METHOD && violation.plan_index == 0
              && violation.replan_target == d.reach_exit && violation.method == d.safe_route && violation.task == -1
              && violation.condition_count == 1 && violation.key_count == 1);
    HTN_CHECK(htn_validation_conditions(validation, conditions, 2, &condition_count) == HTN_OK && condition_count == 1
              && conditions[0].key == d.dangerous && conditions[0].has_actual == 1 && conditions[0].actual.u.i == 0);
    HTN_CHECK(htn_validation_keys(validation, keys, 2, &key_count) == HTN_OK && key_count == 1
              && keys[0] == d.dangerous);
    htn_validation_destroy(validation);
    htn_executable_plan_destroy(plan);
}

HTN_TEST(Capi_ValidatePlan_InfeasibleTask_KeepsTheStateBeforeIt) {
    SafeRoute d;
    htn_executable_plan* plan = d.planned();
    htn_validation* validation = htn_validation_create(d.domain);
    d.set(d.has_key, false);
    htn_violation violation{};
    htn_value walked{};
    HTN_CHECK(htn_validate_plan(validation, plan, d.state, nullptr) == HTN_OK
              && htn_validation_violation(validation, &violation) == 1
              && violation.kind == HTN_VIOLATION_INFEASIBLE_TASK && violation.plan_index == 1
              && violation.task == d.cross_detour && violation.method == -1 && violation.replan_target == d.reach_exit);
    HTN_CHECK(htn_state_get(htn_validation_state(validation), d.walked, &walked) == 1 && walked.u.i == 1
              && htn_state_get(d.state, d.walked, &walked) == 0);
    htn_validation_destroy(validation);
    htn_executable_plan_destroy(plan);
}

HTN_TEST(Capi_ValidatePlan_ValidPlan_HasNoViolation) {
    SafeRoute d;
    htn_executable_plan* plan = d.planned();
    htn_validation* validation = htn_validation_create(d.domain);
    htn_violation violation{};
    int32_t count = -1;
    HTN_CHECK(htn_validate_plan(validation, plan, d.state, nullptr) == HTN_OK
              && htn_validation_violation(validation, &violation) == 0
              && htn_validation_keys(validation, nullptr, 0, &count) == HTN_OK && count == 0);
    htn_validation_destroy(validation);
    htn_executable_plan_destroy(plan);
}

HTN_TEST(Capi_ValidateRemaining_RecordBeyondTasks_ReportsTheCSharpMessage) {
    SafeRoute d;
    htn_validation* validation = htn_validation_create(d.domain);
    const int32_t tasks[] = {d.take_detour};
    const htn_record records[] = {{d.safe_route, d.reach_exit, 0, 2, 0, 0, 0, 0}};
    const int32_t opened[] = {1};
    htn_error error{};
    HTN_CHECK(htn_validate_remaining(validation, tasks, 1, records, opened, 1, d.state, nullptr) == HTN_ERR_ARGUMENT
              && htn_validation_last_error(validation, &error) == HTN_OK
              && error.argument == HTN_ARG_REMAINING_DECOMPOSITIONS
              && validation_message(validation)
                     == "Decomposition of method 'reach_exit.safe_route' spans [0,2) outside a remaining plan of 1 "
                        "tasks.");
    htn_validation_destroy(validation);
}

HTN_TEST(Capi_ValidateRemaining_OpenedFlagDecidesTheCheckedConditions) {
    SafeRoute d;
    htn_validation* validation = htn_validation_create(d.domain);
    const int32_t tasks[] = {d.take_detour, d.cross_detour};
    const htn_record records[] = {{d.safe_route, d.reach_exit, 0, 2, 0, 0, 0, 0}};
    const int32_t unopened[] = {0};
    d.set(d.dangerous, false);
    htn_violation violation{};
    htn_validate_remaining(validation, tasks, 2, records, unopened, 1, d.state, nullptr);
    htn_validation_violation(validation, &violation);
    HTN_CHECK(violation.condition_count == 2 && violation.key_count == 1);
    htn_validation_destroy(validation);
}

HTN_TEST(Capi_ValidatePlan_StateOfAnotherDomain_IsArgument) {
    SafeRoute d;
    SafeRoute other;
    htn_executable_plan* plan = d.planned();
    htn_validation* validation = htn_validation_create(d.domain);
    htn_validation* foreign = htn_validation_create(other.domain);
    HTN_CHECK(htn_validate_plan(validation, plan, other.state, nullptr) == HTN_ERR_ARGUMENT
              && htn_validate_plan(foreign, plan, other.state, nullptr) == HTN_ERR_ARGUMENT);
    htn_validation_destroy(foreign);
    htn_validation_destroy(validation);
    htn_executable_plan_destroy(plan);
}

HTN_TEST(Capi_ValidatePlan_WarmedUp_DoesNotAllocate) {
    SafeRoute d;
    htn_executable_plan* plan = d.planned();
    htn_executable_plan_start_current(plan);
    htn_validation* validation = htn_validation_create(d.domain);
    htn_unsatisfied conditions[4];
    int32_t count = 0;
    d.set(d.dangerous, false);
    htn_validate_plan(validation, plan, d.state, nullptr);
    d.set(d.dangerous, true);
    htn_validate_plan(validation, plan, d.state, nullptr);
    const int64_t before = htn_test::allocation_count();
    d.set(d.dangerous, false);
    htn_validate_plan(validation, plan, d.state, nullptr);
    htn_validation_conditions(validation, conditions, 4, &count);
    htn_executable_plan_advance(plan);
    d.set(d.dangerous, true);
    htn_validate_plan(validation, plan, d.state, nullptr);
    HTN_CHECK(htn_test::allocation_count() == before && count == 1);
    htn_validation_destroy(validation);
    htn_executable_plan_destroy(plan);
}

HTN_TEST(Capi_NullHandles_AreRejected) {
    htn_plan_cursor cursor{};
    htn_violation violation{};
    HTN_CHECK(htn_executable_plan_create(nullptr) == nullptr && htn_executable_plan_copy(nullptr) == nullptr
              && htn_validation_create(nullptr) == nullptr && htn_validation_state(nullptr) == nullptr
              && htn_executable_plan_cursor(nullptr, &cursor) == HTN_ERR_ARGUMENT
              && htn_executable_plan_advance(nullptr) == HTN_ERR_ARGUMENT
              && htn_validation_violation(nullptr, &violation) == HTN_ERR_ARGUMENT
              && htn_validate_plan(nullptr, nullptr, nullptr, nullptr) == HTN_ERR_ARGUMENT);
}
