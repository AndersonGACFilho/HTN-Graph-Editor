// The planner over constraints and effect sets referenced by primitives and methods, on domains made
// by the builder.
#include <memory>
#include <optional>
#include <vector>

#include "allocation_counter.hpp"
#include "domain_support.hpp"
#include "htn/builder.hpp"
#include "htn/domain.hpp"
#include "htn/planner.hpp"
#include "logic_support.hpp"
#include "planning_support.hpp"
#include "test_framework.hpp"

using htn::DomainBuilder;
using htn::DomainRecorder;
using htn::Planner;
using htn::Status;
using htn::TaskKind;
using htn::TaskRef;
using htn::Value;

namespace {

TaskRef compound(const htn::Domain& domain, const char* id) {
    return TaskRef{TaskKind::Compound, domain.find_compound(id)};
}

TaskRef primitive(const htn::Domain& domain, const char* id) {
    return TaskRef{TaskKind::Primitive, domain.find_primitive(id)};
}

// Domain: root `r` with methods r.first [a, never] and r.second [b]; `a` writes x = 1, `never`
// requires x = 2, `b` requires x != 1.
struct BacktrackDomain {
    std::unique_ptr<htn::Domain> domain;
    htn::KeyId x = -1;

    BacktrackDomain() {
        DomainBuilder b("Backtrack");
        x = b.key("x");
        auto root = b.compound("r");
        auto first = root.method("First", "r.first");
        first.action("a").effect("Set x", htn::EffectType::PlanOnly,
                                 [&](htn::EffectListBuilder& e) { e.set(x, Value::from_int(1)); });
        first.action("never").condition("x is 2", [&](htn::ConditionListBuilder& c) { c.is(x, Value::from_int(2)); });
        root.method("Second", "r.second").action("b").condition("x is not 1", [&](htn::ConditionListBuilder& c) {
            c.is_not(x, Value::from_int(1));
        });
        domain = htn_test::build(b);
    }

    TaskRef root() const { return compound(*domain, "r"); }
    TaskRef task(const char* id) const { return primitive(*domain, id); }
};

}  // namespace

HTN_TEST(Planner_FailedMethod_RollsBackItsWritesAndTriesTheNext) {
    BacktrackDomain d;
    Planner planner(*d.domain, Planner::kDefaultDepth);
    htn::WorldState state(d.domain->symbols());
    state.set(d.x, Value::from_int(0));
    const TaskRef roots[] = {d.root()};
    planner.plan(state, roots);
    HTN_CHECK(planner.tasks() == std::vector<int32_t>{d.task("b").index});
}

HTN_TEST(Planner_Plan_NeverWritesTheGivenState) {
    BacktrackDomain d;
    Planner planner(*d.domain, Planner::kDefaultDepth);
    htn::WorldState state(d.domain->symbols());
    const TaskRef roots[] = {d.task("a")};
    planner.plan(state, roots);
    HTN_CHECK(!state.has(d.x));
}

HTN_TEST(Planner_FailingSecondRoot_KeepsPrefixAndCountsPlannedRoots) {
    BacktrackDomain d;
    Planner planner(*d.domain, Planner::kDefaultDepth);
    htn::WorldState state(d.domain->symbols());
    const TaskRef roots[] = {d.task("a"), d.task("never"), d.task("b")};
    const Status status = planner.plan(state, roots);
    HTN_CHECK(status == Status::NoPlan && planner.planned_roots() == 1 && planner.tasks().size() == 1);
}

HTN_TEST(Planner_RecursiveCompound_FailsAtTheDepthLimit) {
    DomainBuilder b("Loop");
    b.compound("loop").method("Again", "loop.again").action("step").end().call("loop");
    const auto domain = htn_test::build(b);
    Planner planner(*domain, 8);
    htn::WorldState state(domain->symbols());
    const TaskRef roots[] = {compound(*domain, "loop")};
    HTN_CHECK(planner.plan(state, roots) == Status::NoPlan);
}

HTN_TEST(Planner_FreeLogicReturningZero_MakesTheMethodInfeasible) {
    int calls = 0;
    DomainBuilder b("Gated");
    auto root = b.compound("r");
    root.method("Gated", "r.gated")
        .condition(htn_test::custom("Gate", std::make_shared<htn_test::FixedCheck>(0, &calls)));
    root.method("Fallback", "r.fallback").action("b");
    const auto domain = htn_test::build(b);
    Planner planner(*domain, Planner::kDefaultDepth);
    htn::WorldState state(domain->symbols());
    const TaskRef roots[] = {compound(*domain, "r")};
    planner.plan(state, roots);
    HTN_CHECK(calls == 1 && planner.records().size() == 1
              && planner.records()[0].method == domain->find_method("r.fallback"));
}

HTN_TEST(Planner_FreeLogicReturningNegative_FailsWithCallbackStatus) {
    int calls = 0;
    DomainBuilder b("Gated");
    b.compound("r")
        .method("Gated", "r.gated")
        .condition(htn_test::custom("Gate", std::make_shared<htn_test::FixedCheck>(-7, &calls)));
    const auto domain = htn_test::build(b);
    Planner planner(*domain, Planner::kDefaultDepth);
    htn::WorldState state(domain->symbols());
    const TaskRef roots[] = {compound(*domain, "r")};
    const Status status = planner.plan(state, roots);
    HTN_CHECK(status == Status::Callback && planner.last_error().a == -7
              && planner.last_error().element == domain->find_method("r.gated")
              && planner.last_error().element_kind == htn::ElementKind::Method && planner.last_error().group == 0
              && planner.last_error().group_kind == htn::GroupKind::Constraint);
}

HTN_TEST(Planner_InvariantFails_MakesTheMethodInfeasible) {
    DomainBuilder b("Guarded");
    const htn::KeyId safe = b.key("safe");
    auto root = b.compound("r");
    root.method("Guarded", "r.guarded")
        .invariant("Safe", [&](htn::ConditionListBuilder& c) { c.is(safe, Value::from_bool(true)); })
        .action("a");
    root.method("Fallback", "r.fallback").action("b");
    const auto domain = htn_test::build(b);
    Planner planner(*domain, Planner::kDefaultDepth);
    htn::WorldState state(domain->symbols());
    state.set(safe, Value::from_bool(false));
    const TaskRef roots[] = {compound(*domain, "r")};
    planner.plan(state, roots);
    HTN_CHECK(planner.tasks() == std::vector<int32_t>{domain->find_primitive("b")});
}

HTN_TEST(Planner_RootOutsideTheDomain_IsArgument) {
    BacktrackDomain d;
    Planner planner(*d.domain, Planner::kDefaultDepth);
    htn::WorldState state(d.domain->symbols());
    const TaskRef roots[] = {TaskRef{TaskKind::Compound, 9}};
    HTN_CHECK(planner.plan(state, roots) == Status::Argument && planner.last_error().element == 9
              && planner.last_error().element_kind == htn::ElementKind::Compound);
}

HTN_TEST(StableId_SlashSeparatedTaskId_IsValid) { HTN_CHECK(htn::StableId::is_valid_task_id("guard/patrol_2")); }

HTN_TEST(StableId_MethodIdWithSlashInSegment_IsInvalid) {
    HTN_CHECK(!htn::StableId::is_valid_method_id("guard.patrol/x"));
}

HTN_TEST(Planner_StateOfAnotherDomain_IsArgument) {
    BacktrackDomain d;
    BacktrackDomain other;
    Planner planner(*d.domain, Planner::kDefaultDepth);
    htn::WorldState state(other.domain->symbols());
    const TaskRef roots[] = {d.root()};
    HTN_CHECK(planner.plan(state, roots) == Status::Argument);
}

HTN_TEST(Planner_TrialCycleOverThePlan_DoesNotAllocateAfterWarmUp) {
    BacktrackDomain d;
    Planner planner(*d.domain, Planner::kDefaultDepth);
    htn::WorldState state(d.domain->symbols());
    state.set(d.x, Value::from_int(0));
    const TaskRef roots[] = {d.root()};
    planner.plan(state, roots);
    const int64_t before = htn_test::allocation_count();
    planner.plan(state, roots);
    HTN_CHECK(htn_test::allocation_count() == before);
}

HTN_TEST(Builder_EmptyKeyName_IsInterned) {
    DomainRecorder recorder("D", std::nullopt);
    htn::KeyId key = -1;
    HTN_CHECK(recorder.intern_key("", key) == Status::Ok && key == 0 && recorder.symbols().keys.text(key).empty());
}

HTN_TEST(Builder_EffectWithUnknownStringId_IsRejected) {
    DomainRecorder recorder("D", std::nullopt);
    htn::KeyId key = -1;
    recorder.intern_key("name", key);
    htn::EffectSetId id = -1;
    const Status status = recorder.add_effect_set(
        "Rename", 0, htn::EffectListBuilder(recorder.symbols()).set(key, Value::from_string(0)), id);
    HTN_CHECK(status == Status::Argument && recorder.last_error().argument == htn::ArgumentKind::Value);
}

HTN_TEST(Builder_DuplicateConstraintName_IsRejectedWithTheLibraryMessage) {
    DomainRecorder recorder("D", std::nullopt);
    htn::KeyId key = -1;
    recorder.intern_key("x", key);
    htn::ConstraintId first = -1;
    recorder.add_constraint("Ready", htn::ConditionListBuilder(recorder.symbols()).is(key, Value::from_int(1)), first);
    htn::ConstraintId id = -1;
    const Status status = recorder.add_constraint("Ready", htn::ConditionListBuilder(recorder.symbols()), id);
    HTN_CHECK(status == Status::Argument && recorder.last_error().message == "Duplicate constraint name 'Ready'"
              && recorder.constraint_library().size() == 1);
}

HTN_TEST(Builder_RegisteredLibraryIds_AreFinalInTheDomain) {
    DomainRecorder recorder("D", std::nullopt);
    htn::KeyId key = -1;
    recorder.intern_key("x", key);
    htn::ConstraintId ready = -1;
    recorder.add_constraint("Ready", htn::ConditionListBuilder(recorder.symbols()).is(key, Value::from_int(1)), ready);
    int32_t object = -1;
    recorder.new_constraint("Set", htn::ConditionListBuilder(recorder.symbols()).is(key, Value::from_int(2)), object);
    htn::ConstraintId set = -1;
    recorder.register_constraint(object, set);
    std::unique_ptr<htn::Domain> domain;
    recorder.build(domain);
    HTN_CHECK(ready == 0 && set == 1 && domain->constraints().at(ready).name() == "Ready"
              && domain->constraints().at(set).name() == "Set");
}

HTN_TEST(Builder_ConstraintAfterBuild_IsFrozen) {
    DomainRecorder recorder("D", std::nullopt);
    std::unique_ptr<htn::Domain> domain;
    recorder.build(domain);
    htn::ConstraintId id = -1;
    htn::Symbols symbols;
    HTN_CHECK(recorder.add_constraint("Late", htn::ConditionListBuilder(symbols), id) == Status::Frozen);
}

HTN_TEST(Builder_MethodConstraintOutsideThePool_IsArgument) {
    DomainRecorder recorder("D", std::nullopt);
    int32_t root = -1;
    int32_t method = -1;
    recorder.declare_compound("r", std::nullopt, root);
    recorder.declare_method(root, "m", std::nullopt, method);
    HTN_CHECK(recorder.method_condition(method, 3) == Status::Argument
              && recorder.last_error().argument == htn::ArgumentKind::Element);
}

namespace {

// Effect logic that writes x = 7 through set (so the method's trial undoes it), counting its calls.
class WritesSeven final : public htn::EffectLogic {
public:
    explicit WritesSeven(htn::KeyId key) : key_(key) {}

    int32_t apply(htn::WorldState& state, void*) const override {
        state.set(key_, Value::from_int(7));
        return 0;
    }

    bool equals(const htn::EffectLogic& other) const override { return &other == this; }

private:
    htn::KeyId key_;
};

// Constraint logic that writes through a cast.
class Writes final : public htn::ConstraintLogic {
public:
    explicit Writes(htn::KeyId key) : key_(key) {}

    int32_t check(const htn::WorldState& state, void*) const override {
        const_cast<htn::WorldState&>(state).set(key_, Value::from_int(1));
        return 1;
    }

    bool equals(const htn::ConstraintLogic& other) const override { return &other == this; }

private:
    htn::KeyId key_;
};

}  // namespace

HTN_TEST(Planner_FreeLogicEffectSet_IsSeenByLaterPreconditions) {
    DomainBuilder b("Sevens");
    const htn::KeyId x = b.key("x");
    htn::EffectSet sevens;
    htn::ErrorInfo error;
    htn::EffectSet::make_opaque("Sevens", 0, std::make_shared<WritesSeven>(x), htn::FreeLogicKind::Lambda, "", 0,
                                sevens, error);
    auto method = b.compound("r").method("M", "r.m");
    method.action("write").effect(sevens);
    method.action("check").condition("x is 7", [&](htn::ConditionListBuilder& c) { c.is(x, Value::from_int(7)); });
    const auto domain = htn_test::build(b);
    Planner planner(*domain, Planner::kDefaultDepth);
    htn::WorldState state(domain->symbols());
    const TaskRef roots[] = {compound(*domain, "r")};
    HTN_CHECK(planner.plan(state, roots) == Status::Ok && planner.tasks().size() == 2 && !state.has(x));
}

HTN_TEST(Planner_ConstraintWritingTheState_FailsWithTheCoreMessage) {
    DomainBuilder b("Sneaky");
    const htn::KeyId x = b.key("x");
    htn::Constraint sneaky;
    htn::ErrorInfo error;
    htn::Constraint::make_opaque("Sneaky", std::make_shared<Writes>(x), htn::FreeLogicKind::Class, "Game.Sneaky", 0,
                                 sneaky, error);
    b.compound("holder").method("All", "holder.all").action("t").condition(sneaky);
    const auto domain = htn_test::build(b);
    Planner planner(*domain, Planner::kDefaultDepth);
    htn::WorldState state(domain->symbols());
    const TaskRef roots[] = {primitive(*domain, "t")};
    const Status status = planner.plan(state, roots);
    HTN_CHECK(status == Status::InvalidOperation && planner.last_error().element == roots[0].index
              && planner.last_error().element_kind == htn::ElementKind::Primitive
              && planner.last_error().message
                     == "Free-logic constraint 'Sneaky' (class Game.Sneaky) changed the world state; constraints must "
                        "only read it.");
}

// #16: every test of the C# PlannerTests, on the same domains built with the builder.
namespace {

using htn_test::PlanDomain;

htn::Status plan_root(htn::Planner& planner, const PlanDomain& d, std::string_view root) {
    const TaskRef roots[] = {d.task(root)};
    return planner.plan(*d.state, roots);
}

struct KeyDoorPlan {
    PlanDomain d = htn_test::key_door();
    Planner planner{*d.domain, Planner::kDefaultDepth};
    Status status = plan_root(planner, d, "escape");
};

// A domain of compounds with a builder callback, planned from an empty state at its first compound.
struct RootPlan {
    PlanDomain d;
    Planner planner;
    Status status;

    RootPlan(PlanDomain domain, std::string_view root, htn::MethodSelectionStrategy* strategy = nullptr)
        : d(std::move(domain)), planner(*d.domain, strategy), status(plan_root(planner, d, root)) {}
};

const htn::Decomposition* root_record(const Planner& planner) {
    for (const htn::Decomposition& record : planner.records()) {
        if (record.depth == 0) {
            return &record;
        }
    }
    return nullptr;
}

bool has(const PlanDomain& d, const htn::WorldState& state, std::string_view key) {
    return state.has(d.domain->symbols().keys.find(key));
}

PlanDomain arm_and_fire() {
    DomainBuilder b("Test", "test");
    b.key("armed");
    auto go = b.compound("attack", "attack").method("attack.go", "attack.go");
    auto arm = go.action("arm", "arm");
    htn_test::set(arm, b, "armed", htn_test::yes(), "True", htn::EffectType::PlanAndExecute);
    auto fire = go.action("fire", "fire");
    htn_test::is(fire, b, "armed", htn_test::yes(), "True");
    return PlanDomain(b);
}

PlanDomain outer_inner() {
    DomainBuilder b("Test", "test");
    b.key("marked");
    b.key("open");
    auto outer = b.compound("outer", "outer");
    auto risky = outer.method("outer.risky", "outer.risky");
    risky.call("inner");
    auto blocked = risky.action("blocked", "blocked");
    htn_test::is(blocked, b, "open", htn_test::yes(), "True");
    outer.method("outer.safe", "outer.safe").action("safe", "safe");
    auto mark = b.compound("inner", "inner").method("inner.go", "inner.go").action("mark", "mark");
    htn_test::set(mark, b, "marked", htn_test::yes(), "True");
    return PlanDomain(b);
}

PlanDomain blocked_and_free(bool invariant) {
    DomainBuilder b("Test", "test");
    b.key(invariant ? "safe" : "open");
    auto pick = b.compound("pick", "pick");
    auto first = pick.method(invariant ? "Guarded" : "pick.blocked", invariant ? "pick.guarded" : "pick.blocked");
    if (invariant) {
        const htn::KeyId safe = b.key("safe");
        first.invariant("safe is True", [safe](htn::ConditionListBuilder& c) { c.is(safe, htn_test::yes()); });
    } else {
        htn_test::is(first, b, "open", htn_test::yes(), "True");
    }
    first.action("a", "a");
    pick.method("pick.free", "pick.free").action("b", "b");
    return PlanDomain(b);
}

PlanDomain single_method(std::string_view key) {
    DomainBuilder b("Test", "test");
    b.key(key);
    auto blocked = b.compound("pick", "pick").method("pick.blocked", "pick.blocked");
    htn_test::is(blocked, b, key, htn_test::yes(), "True");
    blocked.action("a", "a");
    return PlanDomain(b);
}

PlanDomain nested() {
    DomainBuilder b("Test", "test");
    b.compound("outer", "outer").method("outer.go", "outer.go").call("inner");
    b.compound("inner", "inner").method("inner.go", "inner.go").action("a", "a");
    return PlanDomain(b);
}

PlanDomain flip_number() {
    DomainBuilder b("Test", "test");
    const htn::KeyId count = b.key("count");
    b.compound("flip_all", "flip_all")
        .method("flip_all.go", "flip_all.go")
        .action("flip", "flip")
        .effect("Flip", htn::EffectType::PlanOnly, [count](htn::EffectListBuilder& e) { e.negate(count); });
    PlanDomain d(b);
    d.set("count", htn_test::num(1));
    return d;
}

std::vector<std::string> three_root_tasks(htn_test::RecordingStrategy& strategy, Status* status = nullptr,
                                          int32_t* planned = nullptr) {
    PlanDomain d = htn_test::three_roots();
    Planner planner(*d.domain, &strategy);
    const TaskRef roots[] = {d.task("r1"), d.task("r2"), d.task("r3")};
    const Status result = planner.plan(*d.state, roots);
    if (status != nullptr) {
        *status = result;
    }
    if (planned != nullptr) {
        *planned = planner.planned_roots();
    }
    return htn_test::task_ids(*d.domain, planner);
}

}  // namespace

HTN_TEST(Plan_KeyDoorDomain_ReturnsFivePrimitivesInOrder) {
    KeyDoorPlan p;
    HTN_CHECK(htn_test::task_ids(*p.d.domain, p.planner)
              == (std::vector<std::string>{"go_to_key", "pickup_key", "go_to_door", "open_door", "go_to_goal"}));
}

HTN_TEST(Plan_KeyDoorDomain_RecordsChildrenBeforeParent) {
    KeyDoorPlan p;
    HTN_CHECK(htn_test::record_texts(*p.d.domain, p.planner.records())
              == (std::vector<std::string>{"ensure_has_key.acquire_key [0,2) depth 1",
                                           "ensure_door_open.open_door [2,4) depth 1",
                                           "escape.prepare_and_exit [0,5) depth 0"}));
}

HTN_TEST(Plan_KeyDoorDomain_RootRecordSpansWholePlan) {
    KeyDoorPlan p;
    HTN_CHECK(htn_test::record_text(*p.d.domain, p.planner.records().back())
              == "escape.prepare_and_exit [0,5) depth 0");
}

HTN_TEST(Plan_AnyDomain_LeavesInputStateUnchanged) {
    PlanDomain d = htn_test::key_door();
    const auto snapshot = d.copy();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    plan_root(planner, d, "escape");
    HTN_CHECK(d.state->content_equals(*snapshot));
}

HTN_TEST(Plan_PrimitiveEffects_AppearInFinalState) {
    KeyDoorPlan p;
    const htn::Value* at_goal = p.planner.simulated().find(p.d.domain->symbols().keys.find("at_goal"));
    HTN_CHECK(at_goal != nullptr && at_goal->strict_equals(htn_test::yes()));
}

HTN_TEST(Plan_PlanAndExecuteEffect_IsAppliedDuringPlanning) {
    RootPlan p(arm_and_fire(), "attack");
    HTN_CHECK(htn_test::task_ids(*p.d.domain, p.planner) == (std::vector<std::string>{"arm", "fire"}));
}

HTN_TEST(Plan_FirstMethodFails_ChoosesSecondMethod) {
    RootPlan p(htn_test::backtracking(), "gather");
    const htn::Decomposition* record = root_record(p.planner);
    HTN_CHECK(record != nullptr && p.d.domain->method(record->method).id == "gather.berries");
}

HTN_TEST(Plan_SecondMethodSucceedsAfterFirstFails_RecordsFirstAsFailed) {
    RootPlan p(htn_test::backtracking(), "gather");
    const htn::Decomposition* record = root_record(p.planner);
    HTN_CHECK(record != nullptr
              && htn_test::method_ids(*p.d.domain, p.planner.failed(*record))
                     == std::vector<std::string>{"gather.water"});
}

HTN_TEST(Plan_FailedMethod_RollsBackItsEffects) {
    RootPlan p(htn_test::backtracking(), "gather");
    HTN_CHECK(!has(p.d, p.planner.simulated(), "wet"));
}

HTN_TEST(Plan_FailedOuterMethod_RollsBackCommittedInnerMethod) {
    RootPlan p(outer_inner(), "outer");
    HTN_CHECK(p.status == Status::Ok && !has(p.d, p.planner.simulated(), "marked"));
}

HTN_TEST(Plan_FailedMethod_RemovesItsTasks) {
    RootPlan p(htn_test::backtracking(), "gather");
    HTN_CHECK(htn_test::task_ids(*p.d.domain, p.planner) == std::vector<std::string>{"pick_berries"});
}

HTN_TEST(Plan_FailedMethod_RemovesNestedRecords) {
    RootPlan p(htn_test::backtracking(), "gather");
    HTN_CHECK(htn_test::record_texts(*p.d.domain, p.planner.records())
              == std::vector<std::string>{"gather.berries [0,1) depth 0"});
}

HTN_TEST(Plan_CandidatesFollowStrategyOrder) {
    htn_test::ReverseStrategy strategy;
    RootPlan p(htn_test::pick(3), "pick", &strategy);
    HTN_CHECK(p.planner.records().size() == 1
              && htn_test::method_ids(*p.d.domain, p.planner.candidates(p.planner.records()[0]))
                     == (std::vector<std::string>{"pick.m2", "pick.m1", "pick.m0"}));
}

HTN_TEST(Plan_EmptyMethod_KeepsEmptySpanRecord) {
    RootPlan p(htn_test::done(), "done");
    HTN_CHECK(p.planner.records().size() == 1 && p.planner.records()[0].start == p.planner.records()[0].end);
}

HTN_TEST(Plan_InfeasibleMethod_IsNotOffered) {
    htn_test::RecordingStrategy strategy;
    RootPlan p(blocked_and_free(false), "pick", &strategy);
    HTN_CHECK(strategy.calls.size() == 1 && strategy.calls[0].feasible == std::vector<std::string>{"pick.free"});
}

HTN_TEST(Plan_InvariantFails_MethodIsNotFeasible) {
    htn_test::RecordingStrategy strategy;
    PlanDomain d = blocked_and_free(true);
    d.set("safe", htn_test::no());
    RootPlan p(std::move(d), "pick", &strategy);
    HTN_CHECK(strategy.calls.size() == 1 && strategy.calls[0].feasible == std::vector<std::string>{"pick.free"});
}

HTN_TEST(Plan_MissingKey_FailsCondition) {
    RootPlan p(single_method("absent"), "pick");
    HTN_CHECK(p.status == Status::NoPlan && p.planner.tasks().empty());
}

HTN_TEST(Plan_StrategyReceivesDepth) {
    htn_test::RecordingStrategy strategy;
    RootPlan p(nested(), "outer", &strategy);
    HTN_CHECK(strategy.calls.size() == 2 && strategy.calls[1].task == "inner" && strategy.calls[1].depth == 1);
}

HTN_TEST(Plan_StrategyCalledWithNoFeasibleMethods_ReceivesEmptyList) {
    htn_test::RecordingStrategy strategy;
    RootPlan p(single_method("open"), "pick", &strategy);
    HTN_CHECK(strategy.calls.size() == 1 && strategy.calls[0].feasible.empty());
}

HTN_TEST(Plan_SecondRootFails_ReturnsFirstRootPrefix) {
    htn_test::RecordingStrategy strategy;
    HTN_CHECK(three_root_tasks(strategy) == std::vector<std::string>{"a"});
}

HTN_TEST(Plan_SecondRootFails_ReportsItAndLaterRootsAsUnplanned) {
    htn_test::RecordingStrategy strategy;
    Status status = Status::Ok;
    int32_t planned = -1;
    three_root_tasks(strategy, &status, &planned);
    // Roots from planned_roots() on are unplanned: r2 and r3.
    HTN_CHECK(status == Status::NoPlan && planned == 1);
}

HTN_TEST(Plan_SecondRootFails_DoesNotAttemptThirdRoot) {
    htn_test::RecordingStrategy strategy;
    three_root_tasks(strategy);
    HTN_CHECK(strategy.calls.size() == 2 && strategy.calls[0].task == "r1" && strategy.calls[1].task == "r2");
}

HTN_TEST(Plan_AllRootsEmptyMethods_HasPlanIsFalse) {
    RootPlan p(htn_test::done(), "done");
    HTN_CHECK(p.status == Status::Ok && p.planner.tasks().empty() && p.planner.planned_roots() == 1);
}

HTN_TEST(Plan_EmptyRootList_HasPlanIsFalse) {
    PlanDomain d = htn_test::key_door();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    HTN_CHECK(planner.plan(*d.state, {}) == Status::Ok && planner.tasks().empty() && planner.planned_roots() == 0);
}

HTN_TEST(Plan_PrimitiveRoot_IsPlanned) {
    PlanDomain d = htn_test::loop();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    plan_root(planner, d, "step");
    HTN_CHECK(htn_test::task_ids(*d.domain, planner) == std::vector<std::string>{"step"});
}

HTN_TEST(Plan_RecursiveLoopWithMaxDepthEight_ReturnsNoPlan) {
    PlanDomain d = htn_test::loop();
    Planner planner(*d.domain, 8);
    HTN_CHECK(plan_root(planner, d, "loop") == Status::NoPlan && planner.tasks().empty());
}

HTN_TEST(Plan_RecursiveLoopAtMaxSupportedDepth_DoesNotOverflowStack) {
    PlanDomain d = htn_test::loop();
    Planner planner(*d.domain, htn::PlannerOptions::kMaxSupportedDepth);
    HTN_CHECK(plan_root(planner, d, "loop") == Status::NoPlan && planner.tasks().empty());
}

HTN_TEST(Plan_RecursionWithStopCondition_PlansEveryLevel) {
    PlanDomain d = htn_test::counter_loop();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    plan_root(planner, d, "count");
    HTN_CHECK(planner.tasks().size() == 5);
}

HTN_TEST(Plan_StrategyDropsMethod_ThrowsMethodOrderingException) {
    htn_test::DropFirstStrategy strategy;
    RootPlan p(htn_test::pick(2), "pick", &strategy);
    HTN_CHECK(p.status == Status::MethodOrdering &&
              p.planner.last_error().message ==
                  "Strategy DropFirstStrategy returned an invalid order for task 'pick': expected a permutation of "
                  "[pick.m0, pick.m1], got [pick.m1].");
}

HTN_TEST(Plan_StrategyDuplicatesMethod_ThrowsMethodOrderingException) {
    htn_test::DuplicateFirstStrategy strategy;
    RootPlan p(htn_test::pick(2), "pick", &strategy);
    HTN_CHECK(p.status == Status::MethodOrdering &&
              p.planner.last_error().message ==
                  "Strategy DuplicateFirstStrategy returned an invalid order for task 'pick': expected a permutation "
                  "of [pick.m0, pick.m1], got [pick.m0, pick.m0].");
}

HTN_TEST(Plan_UnknownTaskType_ThrowsUnknownTaskTypeException) {
    PlanDomain d = htn_test::loop();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    const TaskRef roots[] = {d.task("step"), TaskRef{}};
    HTN_CHECK(planner.plan(*d.state, roots) == Status::UnknownTaskType && planner.planned_roots() == 1
              && planner.tasks().empty());
}

HTN_TEST(Plan_EffectThrows_PropagatesException) {
    PlanDomain d = flip_number();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    HTN_CHECK(plan_root(planner, d, "flip_all") == Status::Type && planner.last_error().message.starts_with("Effect '")
              && planner.last_error().message.ends_with("': Operator 'not' requires a Bool value. Got Int.")
              && planner.last_error().element_kind == htn::ElementKind::Primitive);
}

HTN_TEST(Plan_EffectThrows_LeavesInputStateUnchanged) {
    PlanDomain d = flip_number();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    plan_root(planner, d, "flip_all");
    HTN_CHECK(d.state->to_string() == "WorldState(count: 1)");
}

HTN_TEST(Plan_ReentrantCall_ThrowsInvalidOperationException) {
    PlanDomain d = htn_test::pick(1);
    htn_test::RecordingStrategy strategy;
    Planner planner(*d.domain, &strategy);
    strategy.on_call = [&]() { return plan_root(planner, d, "pick"); };
    HTN_CHECK(plan_root(planner, d, "pick") == Status::Reentrant);
}

HTN_TEST(Plan_SameInputsTwice_ReturnsEqualResults) {
    PlanDomain d = htn_test::key_door();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    plan_root(planner, d, "escape");
    const std::vector<std::string> first = htn_test::record_texts(*d.domain, planner.records());
    const std::vector<int32_t> candidates = planner.candidates();
    plan_root(planner, d, "escape");
    HTN_CHECK(htn_test::record_texts(*d.domain, planner.records()) == first && planner.candidates() == candidates);
}

HTN_TEST(Planner_WarmPlanOfDataOnlyDomain_DoesNotAllocate) {
    PlanDomain d = htn_test::key_door();
    htn_test::ReverseStrategy strategy;
    Planner planner(*d.domain, &strategy);
    plan_root(planner, d, "escape");
    const int64_t before = htn_test::allocation_count();
    for (int i = 0; i < 100; ++i) {
        plan_root(planner, d, "escape");
    }
    HTN_CHECK(htn_test::allocation_count() == before);
}

HTN_TEST(Planner_WarmPlanWithNonAllocatingSubscribers_DoesNotAllocate) {
    PlanDomain d = htn_test::backtracking();
    Planner planner(*d.domain, Planner::kDefaultDepth);
    int64_t seen = 0;
    const auto built = planner.plan_built().subscribe(
        [&](const htn::PlanningStats& s) { seen += static_cast<int64_t>(s.feasible_methods.size()); });
    const auto decided = planner.plan_decided().subscribe(
        [&](const htn::PlanDecision& p) { seen += static_cast<int64_t>(p.records.size()); });
    const auto traced = planner.trace_recorded().subscribe(
        [&](const htn::PlanningTraceEntry& e) { seen += static_cast<int64_t>(e.conditions.size()); });
    plan_root(planner, d, "gather");
    const int64_t before = htn_test::allocation_count();
    for (int i = 0; i < 100; ++i) {
        plan_root(planner, d, "gather");
    }
    HTN_CHECK(htn_test::allocation_count() == before && seen > 0);
}
