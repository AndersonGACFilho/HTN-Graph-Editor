// #20: every test of the C# PlanValidatorTests on the core's validator (tasks and records are indices of a
// test domain; `Throws<X>Exception` reads as the status), the five worked examples of rule 10, and the
// sharing, context and allocation cases.
#include <memory>
#include <string>
#include <vector>

#include "allocation_counter.hpp"
#include "execution_support.hpp"
#include "htn/execution.hpp"
#include "planning_support.hpp"
#include "test_framework.hpp"

namespace {

using htn_test::Change;
using htn_test::Cond;
using htn_test::execution_case;
using htn_test::ExecutionCase;
using htn_test::needs;
using htn_test::no;
using htn_test::num;
using htn_test::RecordSpec;
using htn_test::Requirement;
using htn_test::set_to;
using htn_test::TaskSpec;
using htn_test::yes;

const htn::PlanValidator kValidator;

/** A validation of a case's tasks and records from `state`; status and result. */
struct Outcome {
    htn::Status status = htn::Status::Ok;
    htn::ErrorInfo error;
    std::unique_ptr<htn::PlanValidation> validation;

    const htn::PlanViolation& violation() const { return validation->violation(); }
};

Outcome validate(const ExecutionCase& c, const htn::WorldState& state) {
    Outcome out;
    out.validation = std::make_unique<htn::PlanValidation>(c.domain->symbols());
    out.status = kValidator.validate(*c.domain, c.tasks, c.records, state, nullptr, *out.validation, out.error);
    return out;
}

Outcome validate(const ExecutionCase& c, const std::vector<Cond>& entries = {}) {
    return validate(c, *c.state(entries));
}

TaskSpec task(std::string id, std::vector<Requirement> preconditions = {}, std::vector<Change> effects = {}) {
    return TaskSpec{std::move(id), std::move(preconditions), std::move(effects)};
}

// [walk (walked = true), open (has_key)] from has_key false: infeasible at 1 (C# Infeasible()).
ExecutionCase infeasible_case() {
    return execution_case({task("walk", {}, {set_to("walked", yes())}), task("open", {needs("has_key", yes())})});
}

// Case 10: [walk_south], check_area.sweep [0,1) depth 1 and patrol.night_shift [0,1) depth 0, both opened, both
// with the invariant is_night.
ExecutionCase case_ten() {
    return execution_case({task("walk_south")},
                          {RecordSpec{"check_area", "sweep", 0, 1, 1, true, {}, {needs("is_night", yes())}},
                           RecordSpec{"patrol", "night_shift", 0, 1, 0, true, {}, {needs("is_night", yes())}}});
}

bool is_kind(const Outcome& outcome, htn::PlanViolationKind kind) {
    return outcome.status == htn::Status::Ok && !outcome.validation->is_valid() && outcome.violation().kind == kind;
}

bool value_is(const htn::WorldState& state, const ExecutionCase& c, std::string_view key, const htn::Value& value) {
    const htn::Value* found = state.find(c.domain->symbols().keys.find(key));
    return found != nullptr && found->strict_equals(value);
}

}  // namespace

HTN_TEST(Validate_EmptyPlan_IsValid) {
    const ExecutionCase c = execution_case({});
    const Outcome outcome = validate(c);
    HTN_CHECK(outcome.status == htn::Status::Ok && outcome.validation->is_valid());
}

HTN_TEST(Validate_AllConditionsHold_IsValid) {
    htn_test::PlanDomain d = htn_test::key_door();
    htn::Planner planner(*d.domain, htn::Planner::kDefaultDepth);
    const htn::TaskRef roots[] = {d.task("escape")};
    planner.plan(*d.state, roots);
    htn::ExecutablePlan plan;
    htn::ErrorInfo error;
    htn::ExecutablePlan::from_planner(planner, plan, error);
    htn::PlanValidation validation(d.domain->symbols());
    HTN_CHECK(kValidator.validate(plan, *d.state, nullptr, validation, error) == htn::Status::Ok
              && validation.is_valid() && plan.tasks().size() == 5);
}

HTN_TEST(Validate_PrimitivePreconditionFails_ReturnsInfeasibleTask) {
    const ExecutionCase c = infeasible_case();
    HTN_CHECK(is_kind(validate(c, {{"has_key", no()}}), htn::PlanViolationKind::InfeasibleTask));
}

HTN_TEST(Validate_PrimitivePreconditionFails_ReportsPlanIndex) {
    const ExecutionCase c = infeasible_case();
    HTN_CHECK(validate(c, {{"has_key", no()}}).violation().plan_index == 1);
}

HTN_TEST(Validate_PrimitivePreconditionFails_ReportsFailedKeys) {
    const ExecutionCase c =
        execution_case({task("open", {Requirement{"Ready", {Cond{"has_key", yes()}, Cond{"unlocked", yes()}}}})});
    const Outcome outcome = validate(c, {{"has_key", no()}, {"unlocked", no()}});
    HTN_CHECK(c.key_names(outcome.validation->failed_condition_keys())
              == (std::vector<std::string>{"has_key", "unlocked"}));
}

HTN_TEST(Validate_PrimitiveMissingKey_ReturnsInfeasibleTask) {
    const ExecutionCase c = execution_case({task("open", {needs("has_key", yes())})});
    HTN_CHECK(is_kind(validate(c), htn::PlanViolationKind::InfeasibleTask));
}

HTN_TEST(Validate_LaterTaskNeedsEarlierEffect_IsValid) {
    const ExecutionCase c =
        execution_case({task("pickup", {}, {set_to("has_key", yes())}), task("open", {needs("has_key", yes())})});
    HTN_CHECK(validate(c, {{"has_key", no()}}).validation->is_valid());
}

HTN_TEST(Validate_PlanAndExecuteAndPlanOnlyEffects_BothSimulated) {
    const ExecutionCase c = execution_case({task("a", {}, {set_to("x", yes(), htn::EffectType::PlanOnly)}),
                                            task("b", {}, {set_to("y", yes(), htn::EffectType::PlanAndExecute)}),
                                            task("c", {Requirement{"Both", {Cond{"x", yes()}, Cond{"y", yes()}}}})});
    HTN_CHECK(validate(c).validation->is_valid());
}

HTN_TEST(Validate_ReusedPrimitiveInSecondMethod_TargetsSecondCompound) {
    const ExecutionCase c = execution_case({task("open_crate", {needs("has_crowbar", yes())})},
                                           {RecordSpec{"loot_room_b", "pry", 0, 1, 0, true, {}, {}}});
    const Outcome outcome = validate(c, {{"has_crowbar", no()}});
    HTN_CHECK(is_kind(outcome, htn::PlanViolationKind::InfeasibleTask)
              && c.compound_id(outcome.violation().replan_target) == "loot_room_b"
              && c.key_names(outcome.validation->failed_condition_keys()) == std::vector<std::string>{"has_crowbar"});
}

HTN_TEST(Validate_PrimitiveOutsideAnyRecord_TargetIsNull) {
    const ExecutionCase c = infeasible_case();
    HTN_CHECK(validate(c, {{"has_key", no()}}).violation().replan_target == -1);
}

HTN_TEST(Validate_UnopenedMethodPreconditionFails_ReturnsUnjustifiedMethod) {
    const ExecutionCase c = execution_case(
        {task("run")}, {RecordSpec{"take_cover", "run_and_hide", 0, 1, 0, false, {needs("enemy_visible", yes())}, {}}});
    HTN_CHECK(is_kind(validate(c, {{"enemy_visible", no()}}), htn::PlanViolationKind::UnjustifiedMethod));
}

HTN_TEST(Validate_OpenedMethodPreconditionFails_IsValid) {
    const ExecutionCase c =
        execution_case({task("run_to_cover"), task("crouch")},
                       {RecordSpec{"take_cover", "run_and_hide", 0, 2, 0, true, {needs("enemy_visible", yes())}, {}}});
    HTN_CHECK(validate(c, {{"enemy_visible", no()}}).validation->is_valid());
}

HTN_TEST(Validate_OpenedMethodInvariantFails_ReturnsUnjustifiedMethod) {
    const ExecutionCase c = execution_case(
        {task("take_detour"), task("cross_detour")},
        {RecordSpec{"reach_exit", "safe_route", 0, 2, 0, true, {}, {needs("route_is_dangerous", yes())}}});
    const Outcome outcome = validate(c, {{"route_is_dangerous", no()}});
    HTN_CHECK(is_kind(outcome, htn::PlanViolationKind::UnjustifiedMethod) && outcome.violation().plan_index == 0
              && c.compound_id(outcome.violation().replan_target) == "reach_exit"
              && c.key_names(outcome.validation->failed_condition_keys())
                     == std::vector<std::string>{"route_is_dangerous"});
}

HTN_TEST(Validate_UnopenedMethodInvariantFails_ReturnsUnjustifiedMethod) {
    const ExecutionCase c = execution_case(
        {task("go")},
        {RecordSpec{"reach_exit", "safe_route", 0, 1, 0, false, {}, {needs("route_is_dangerous", yes())}}});
    HTN_CHECK(is_kind(validate(c, {{"route_is_dangerous", no()}}), htn::PlanViolationKind::UnjustifiedMethod));
}

HTN_TEST(Validate_UnjustifiedMethod_ReportsMethod) {
    const ExecutionCase c = execution_case(
        {task("go")},
        {RecordSpec{"reach_exit", "safe_route", 0, 1, 0, true, {}, {needs("route_is_dangerous", yes())}}});
    HTN_CHECK(c.method_id(validate(c, {{"route_is_dangerous", no()}}).violation().method) == "reach_exit.safe_route");
}

HTN_TEST(Validate_UnjustifiedMethod_FailedConditionsListPreconditionsBeforeInvariants) {
    const ExecutionCase c = execution_case(
        {task("go")},
        {RecordSpec{"reach_exit", "safe_route", 0, 1, 0, false, {needs("a", yes())}, {needs("b", yes())}}});
    const Outcome outcome = validate(c, {{"a", no()}, {"b", no()}});
    std::vector<std::string> keys;
    for (const htn::Unsatisfied& entry : outcome.validation->failed_conditions()) {
        const htn::Constraint& constraint = c.domain->constraints().at(entry.constraint);
        keys.emplace_back(
            c.domain->symbols().keys.text(constraint.conditions()[static_cast<std::size_t>(entry.condition)].key));
    }
    HTN_CHECK(keys == (std::vector<std::string>{"a", "b"}));
}

HTN_TEST(Validate_OuterAndInnerOpenAtSameIndex_ReportsOuterFirst) {
    const ExecutionCase c = case_ten();
    HTN_CHECK(c.method_id(validate(c, {{"is_night", no()}}).violation().method) == "patrol.night_shift");
}

HTN_TEST(Validate_InnerMethodContainsIndex_UnjustifiedTargetsOwnCompound) {
    const ExecutionCase c = case_ten();
    HTN_CHECK(c.compound_id(validate(c, {{"is_night", no()}}).violation().replan_target) == "patrol");
}

HTN_TEST(Validate_EmptySpanAtCursor_CheckedByPreconditions) {
    const ExecutionCase c = execution_case(
        {task("strike")}, {RecordSpec{"ensure_armed", "already_armed", 0, 0, 1, false, {needs("armed", yes())}, {}},
                           RecordSpec{"strike_target", "strike", 0, 1, 1, false, {}, {}}});
    const Outcome outcome = validate(c, {{"armed", no()}});
    HTN_CHECK(c.method_id(outcome.violation().method) == "ensure_armed.already_armed"
              && outcome.violation().plan_index == 0
              && c.compound_id(outcome.violation().replan_target) == "ensure_armed");
}

HTN_TEST(Validate_TrailingEmptySpanFails_ReportsIndexEqualToCount) {
    const ExecutionCase c =
        execution_case({task("work")}, {RecordSpec{"finish", "check", 1, 1, 0, false, {needs("done", yes())}, {}}});
    HTN_CHECK(validate(c, {{"done", no()}}).violation().plan_index == 1);
}

HTN_TEST(Validate_MethodCheckedBeforeTaskAtSameIndex) {
    const ExecutionCase c = execution_case({task("act", {needs("able", yes())})},
                                           {RecordSpec{"go", "now", 0, 1, 0, false, {needs("ready", yes())}, {}}});
    HTN_CHECK(is_kind(validate(c), htn::PlanViolationKind::UnjustifiedMethod));
}

HTN_TEST(Validate_Violation_StateBeforeViolationHoldsEarlierEffects) {
    const ExecutionCase c = infeasible_case();
    const Outcome outcome = validate(c, {{"has_key", no()}});
    HTN_CHECK(value_is(outcome.validation->state_before_violation(), c, "walked", yes()));
}

HTN_TEST(Validate_Violation_StateBeforeViolationIsSnapshot) {
    const ExecutionCase c = infeasible_case();
    const Outcome outcome = validate(c, {{"has_key", no()}});
    htn::WorldState copy(c.domain->symbols());
    copy.assign(outcome.validation->state_before_violation());
    copy.set(c.domain->symbols().keys.find("walked"), no());
    HTN_CHECK(value_is(outcome.validation->state_before_violation(), c, "walked", yes()));
}

HTN_TEST(Validate_AnyPlan_LeavesInputStateUnchanged) {
    const ExecutionCase c = execution_case({task("pickup", {}, {set_to("has_key", yes())})});
    const auto state = c.state({{"has_key", no()}});
    validate(c, *state);
    HTN_CHECK(value_is(*state, c, "has_key", no()) && state->version() == 1);
}

HTN_TEST(Validate_ExecutablePlanOverload_UsesRemainingParts) {
    const ExecutionCase c = execution_case({task("done"), task("open", {needs("has_key", yes())})});
    htn::ExecutablePlan plan;
    htn::ErrorInfo error;
    c.plan().advance(plan, error);
    htn::PlanValidation validation(c.domain->symbols());
    HTN_CHECK(kValidator.validate(plan, *c.state(), nullptr, validation, error) == htn::Status::Ok
              && !validation.is_valid() && validation.violation().plan_index == 0);
}

HTN_TEST(Validate_RecordBeyondPlan_ThrowsArgumentOutOfRangeException) {
    const ExecutionCase c = execution_case({task("a")}, {RecordSpec{"go", "now", 0, 2, 0, false, {}, {}}});
    const Outcome outcome = validate(c);
    HTN_CHECK(outcome.status == htn::Status::Argument
              && outcome.error.argument == htn::ArgumentKind::RemainingDecompositions && outcome.error.a == 0
              && outcome.error.message
                     == "Decomposition of method 'go.now' spans [0,2) outside a remaining plan of 1 tasks."
              && outcome.validation->is_valid());
}

HTN_TEST(Validate_EffectThrows_PropagatesException) {
    const ExecutionCase c =
        execution_case({task("flip", {}, {Change{"Flip", "count", htn::Value(), htn::EffectType::PlanOnly, true}})});
    const Outcome outcome = validate(c, {{"count", num(1)}});
    HTN_CHECK(outcome.status == htn::Status::Type && outcome.error.element == c.tasks[0]
              && outcome.error.element_kind == htn::ElementKind::Primitive && outcome.validation->is_valid());
}

// The worked examples of #20 rule 10 (cases 3, 4, 6, 7 and 10) through executable plans at the cursor states
// that produce them.
HTN_TEST(Validate_WorkedExamples_ProduceTheStatedOutcomes) {
    const auto at = [](const ExecutionCase& c, int32_t advance, bool start) {
        htn::ExecutablePlan plan = c.plan();
        htn::ErrorInfo error;
        for (int32_t i = 0; i < advance; ++i) {
            plan.advance(plan, error);
        }
        if (start) {
            plan.start_current(plan, error);
        }
        return plan;
    };
    const auto run = [](const ExecutionCase& c, const htn::ExecutablePlan& plan, const std::vector<Cond>& entries) {
        htn::PlanValidation validation(c.domain->symbols());
        htn::ErrorInfo error;
        kValidator.validate(plan, *c.state(entries), nullptr, validation, error);
        if (validation.is_valid()) {
            return std::string("valid");
        }
        const htn::PlanViolation& v = validation.violation();
        std::string text = v.kind == htn::PlanViolationKind::InfeasibleTask ? "INFEASIBLE_TASK" : "UNJUSTIFIED_METHOD";
        text += " " + std::to_string(v.plan_index) + " " + c.compound_id(v.replan_target) + " " + c.method_id(v.method)
                + " [";
        for (const std::string& key : c.key_names(validation.failed_condition_keys())) {
            text += key + ";";
        }
        return text + "]";
    };
    // Case 3: safe_route opened by take_detour running; route_is_dangerous now false.
    const ExecutionCase three =
        execution_case({task("take_detour"), task("cross_detour")}, {RecordSpec{"reach_exit",
                                                                                "safe_route",
                                                                                0,
                                                                                2,
                                                                                0,
                                                                                false,
                                                                                {needs("route_is_dangerous", yes())},
                                                                                {needs("route_is_dangerous", yes())}}});
    HTN_CHECK(run(three, at(three, 0, true), {{"route_is_dangerous", no()}})
              == "UNJUSTIFIED_METHOD 0 reach_exit reach_exit.safe_route [route_is_dangerous;]");
    // Case 4: loot_room_b.pry opened; has_crowbar false.
    const ExecutionCase four = execution_case({task("open_crate", {needs("has_crowbar", yes())})},
                                              {RecordSpec{"loot_room_b", "pry", 0, 1, 0, false, {}, {}}});
    HTN_CHECK(run(four, at(four, 0, true), {{"has_crowbar", no()}})
              == "INFEASIBLE_TASK 0 loot_room_b - [has_crowbar;]");
    // Case 6: run_and_hide opened by run_to_cover; its precondition enemy_visible became false.
    const ExecutionCase six =
        execution_case({task("run_to_cover"), task("crouch")},
                       {RecordSpec{"take_cover", "run_and_hide", 0, 2, 0, false, {needs("enemy_visible", yes())}, {}}});
    HTN_CHECK(run(six, at(six, 0, true), {{"enemy_visible", no()}}) == "valid");
    // Case 7: plan [walk, strike] at cursor 1; already_armed [1,1) not opened; armed false.
    const ExecutionCase seven =
        execution_case({task("walk"), task("strike")},
                       {RecordSpec{"approach", "walk", 0, 1, 1, false, {}, {}},
                        RecordSpec{"ensure_armed", "already_armed", 1, 1, 1, false, {needs("armed", yes())}, {}},
                        RecordSpec{"strike_target", "strike", 1, 2, 1, false, {}, {}}});
    HTN_CHECK(run(seven, at(seven, 1, false), {{"armed", no()}})
              == "UNJUSTIFIED_METHOD 0 ensure_armed ensure_armed.already_armed [armed;]");
    // Case 10: [walk_north, walk_south] at cursor 1; both records opened; is_night false.
    const ExecutionCase ten =
        execution_case({task("walk_north"), task("walk_south")},
                       {RecordSpec{"check_area", "sweep", 0, 2, 1, false, {}, {needs("is_night", yes())}},
                        RecordSpec{"patrol", "night_shift", 0, 2, 0, false, {}, {needs("is_night", yes())}}});
    HTN_CHECK(run(ten, at(ten, 1, false), {{"is_night", no()}})
              == "UNJUSTIFIED_METHOD 0 patrol patrol.night_shift [is_night;]");
}

HTN_TEST(Validate_EmptyExecutablePlan_IsValid) {
    const ExecutionCase c = execution_case({});
    htn::PlanValidation validation(c.domain->symbols());
    htn::ErrorInfo error;
    HTN_CHECK(kValidator.validate(htn::ExecutablePlan(), *c.state(), nullptr, validation, error) == htn::Status::Ok
              && validation.is_valid());
}

HTN_TEST(Validate_StateOfAnotherDomain_ReturnsArgument) {
    const ExecutionCase c = infeasible_case();
    const ExecutionCase other = infeasible_case();
    HTN_CHECK(validate(c, *other.state()).status == htn::Status::Argument);
}

HTN_TEST(Validate_SameValidatorTwoResults_KeepsEachOutcome) {
    const ExecutionCase c = infeasible_case();
    const Outcome failing = validate(c, {{"has_key", no()}});
    const Outcome passing = validate(c, {{"has_key", yes()}});
    HTN_CHECK(!failing.validation->is_valid() && passing.validation->is_valid());
}

HTN_TEST(Validate_WarmedUp_DoesNotAllocate) {
    const ExecutionCase c = execution_case(
        {task("take_detour", {}, {set_to("walked", yes())}), task("cross_detour", {needs("has_key", yes())})},
        {RecordSpec{"reach_exit",
                    "safe_route",
                    0,
                    2,
                    0,
                    false,
                    {needs("route_is_dangerous", yes())},
                    {needs("route_is_dangerous", yes())}},
         RecordSpec{"loot_room_b", "pry", 1, 2, 1, false, {}, {}}});
    const auto valid = c.state({{"route_is_dangerous", yes()}, {"has_key", yes()}});
    const auto unjustified = c.state({{"route_is_dangerous", no()}, {"has_key", yes()}});
    const auto infeasible = c.state({{"route_is_dangerous", yes()}, {"has_key", no()}});
    htn::ExecutablePlan plan;
    htn::ErrorInfo error;
    c.plan().start_current(plan, error);
    htn::PlanValidation validation(c.domain->symbols());
    for (const htn::WorldState* state : {valid.get(), unjustified.get(), infeasible.get()}) {
        kValidator.validate(plan, *state, nullptr, validation, error);
    }
    const int64_t before = htn_test::allocation_count();
    kValidator.validate(plan, *valid, nullptr, validation, error);
    const bool first = validation.is_valid();
    kValidator.validate(plan, *unjustified, nullptr, validation, error);
    const bool second = validation.violation().kind == htn::PlanViolationKind::UnjustifiedMethod;
    kValidator.validate(plan, *infeasible, nullptr, validation, error);
    const bool third = validation.violation().kind == htn::PlanViolationKind::InfeasibleTask;
    HTN_CHECK(htn_test::allocation_count() == before && first && second && third);
}
