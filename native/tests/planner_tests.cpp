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
