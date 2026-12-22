// The planner over constraints and effect sets referenced by primitives and methods.
#include <memory>
#include <vector>

#include "htn/domain.hpp"
#include "htn/planner.hpp"
#include "allocation_counter.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"

using htn::Domain;
using htn::Planner;
using htn::Status;
using htn::Value;

namespace {

// A constraint `name` of the domain holding `key op value`.
htn::ConstraintId constraint(Domain& domain, const char* name, htn::KeyId key, htn::ConditionOp op,
                             const Value& value) {
    htn::ConstraintId id = -1;
    domain.add_constraint(name, htn::ConditionListBuilder(domain.symbols()).append(key, op, value), id);
    return id;
}

// An effect set `name` of the domain holding `key op operand`.
htn::EffectSetId effect_set(Domain& domain, const char* name, htn::KeyId key, htn::EffectOp op, const Value& operand) {
    htn::EffectSetId id = -1;
    domain.add_effect_set(name, static_cast<int32_t>(htn::EffectType::PlanOnly),
                          htn::EffectListBuilder(domain.symbols()).append(key, op, operand), id);
    return id;
}

// A free-logic constraint `name` of the domain answering `result`, counting its calls.
htn::ConstraintId fixed(Domain& domain, const char* name, int32_t result, int* calls) {
    htn::ConstraintId id = -1;
    domain.add_opaque_constraint(name, std::make_shared<htn_test::FixedCheck>(result, calls),
                                 htn::FreeLogicKind::Lambda, "planner_tests.cpp", 1, id);
    return id;
}

// Domain: root `r` with methods r.first [deep, fails at its second step] and r.second [b].
// `a` writes x = 1 and always plans; `never` requires x = 2; `b` requires x != 1.
struct BacktrackDomain {
    Domain domain;
    htn::KeyId x = -1;
    htn::TaskId root = -1, a = -1, never = -1, b = -1;
    htn::MethodId first = -1, second = -1;

    BacktrackDomain() {
        domain.intern_key("x", x);
        domain.add_primitive("a", a);
        domain.add_primitive("never", never);
        domain.add_primitive("b", b);
        domain.add_primitive_effect_set(a, effect_set(domain, "Set x", x, htn::EffectOp::Set, Value::from_int(1)));
        domain.add_primitive_constraint(never,
                                        constraint(domain, "x is 2", x, htn::ConditionOp::Equal, Value::from_int(2)));
        domain.add_primitive_constraint(
            b, constraint(domain, "x is not 1", x, htn::ConditionOp::NotEqual, Value::from_int(1)));
        domain.add_compound("r", root);
        domain.add_method(root, "r.first", first);
        domain.add_method_subtask(first, a);
        domain.add_method_subtask(first, never);
        domain.add_method(root, "r.second", second);
        domain.add_method_subtask(second, b);
        domain.freeze();
    }
};

}  // namespace

HTN_TEST(Planner_FailedMethod_RollsBackItsWritesAndTriesTheNext) {
    BacktrackDomain d;
    Planner planner(d.domain, Planner::kDefaultDepth);
    htn::WorldState state(d.domain.symbols());
    state.set(d.x, Value::from_int(0));
    const htn::TaskId roots[] = {d.root};
    planner.plan(state, roots);
    HTN_CHECK(planner.tasks() == std::vector<htn::TaskId>{d.b});
}

HTN_TEST(Planner_Plan_NeverWritesTheGivenState) {
    BacktrackDomain d;
    Planner planner(d.domain, Planner::kDefaultDepth);
    htn::WorldState state(d.domain.symbols());
    const htn::TaskId roots[] = {d.a};
    planner.plan(state, roots);
    HTN_CHECK(!state.has(d.x));
}

HTN_TEST(Planner_FailingSecondRoot_KeepsPrefixAndCountsPlannedRoots) {
    BacktrackDomain d;
    Planner planner(d.domain, Planner::kDefaultDepth);
    htn::WorldState state(d.domain.symbols());
    const htn::TaskId roots[] = {d.a, d.never, d.b};
    const Status status = planner.plan(state, roots);
    HTN_CHECK(status == Status::NoPlan && planner.planned_roots() == 1 && planner.tasks().size() == 1);
}

HTN_TEST(Planner_RecursiveCompound_FailsAtTheDepthLimit) {
    Domain domain;
    htn::TaskId loop = -1, step = -1;
    htn::MethodId again = -1;
    domain.add_primitive("step", step);
    domain.add_compound("loop", loop);
    domain.add_method(loop, "loop.again", again);
    domain.add_method_subtask(again, step);
    domain.add_method_subtask(again, loop);
    domain.freeze();
    Planner planner(domain, 8);
    htn::WorldState state(domain.symbols());
    const htn::TaskId roots[] = {loop};
    HTN_CHECK(planner.plan(state, roots) == Status::NoPlan);
}

HTN_TEST(Planner_FreeLogicReturningZero_MakesTheMethodInfeasible) {
    Domain other;
    htn::TaskId root = -1, b = -1;
    htn::MethodId gated = -1, fallback = -1;
    int calls = 0;
    other.add_primitive("b", b);
    other.add_compound("r", root);
    other.add_method(root, "r.gated", gated);
    other.add_method_constraint(gated, fixed(other, "Gate", 0, &calls));
    other.add_method(root, "r.fallback", fallback);
    other.add_method_subtask(fallback, b);
    other.freeze();
    Planner planner(other, Planner::kDefaultDepth);
    htn::WorldState state(other.symbols());
    const htn::TaskId roots[] = {root};
    planner.plan(state, roots);
    HTN_CHECK(calls == 1 && planner.records().size() == 1 && planner.records()[0].method == fallback);
}

HTN_TEST(Planner_FreeLogicReturningNegative_FailsWithCallbackStatus) {
    Domain domain;
    htn::TaskId root = -1;
    htn::MethodId gated = -1;
    int calls = 0;
    domain.add_compound("r", root);
    domain.add_method(root, "r.gated", gated);
    domain.add_method_constraint(gated, fixed(domain, "Gate", -7, &calls));
    domain.freeze();
    Planner planner(domain, Planner::kDefaultDepth);
    htn::WorldState state(domain.symbols());
    const htn::TaskId roots[] = {root};
    const Status status = planner.plan(state, roots);
    HTN_CHECK(status == Status::Callback && planner.last_error().a == -7 && planner.last_error().element == gated
              && planner.last_error().group == 0 && planner.last_error().group_kind == htn::GroupKind::Constraint);
}

HTN_TEST(Domain_InvalidTaskId_IsRejected) {
    Domain domain;
    htn::TaskId task = -1;
    HTN_CHECK(domain.add_primitive("Go To", task) == Status::InvalidId);
}

HTN_TEST(Domain_DuplicateTaskId_IsRejected) {
    Domain domain;
    htn::TaskId first = -1, second = -1;
    domain.add_primitive("go", first);
    HTN_CHECK(domain.add_compound("go", second) == Status::DuplicateId);
}

HTN_TEST(Domain_MethodIdOfAnotherCompound_IsRejected) {
    Domain domain;
    htn::TaskId compound = -1;
    htn::MethodId method = -1;
    domain.add_compound("escape", compound);
    HTN_CHECK(domain.add_method(compound, "other.way", method) == Status::InvalidId);
}

HTN_TEST(Domain_AddAfterFreeze_IsFrozen) {
    Domain domain;
    domain.freeze();
    htn::TaskId task = -1;
    HTN_CHECK(domain.add_primitive("go", task) == Status::Frozen);
}

HTN_TEST(Domain_SlashSeparatedTaskId_IsValid) { HTN_CHECK(htn::is_valid_task_id("guard/patrol_2")); }

HTN_TEST(Domain_MethodIdWithSlashInSegment_IsInvalid) { HTN_CHECK(!htn::is_valid_method_id("guard.patrol/x")); }

HTN_TEST(Planner_StateOfAnotherDomain_IsArgument) {
    BacktrackDomain d;
    BacktrackDomain other;
    Planner planner(d.domain, Planner::kDefaultDepth);
    htn::WorldState state(other.domain.symbols());
    const htn::TaskId roots[] = {d.root};
    HTN_CHECK(planner.plan(state, roots) == Status::Argument);
}

HTN_TEST(Planner_TrialCycleOverThePlan_DoesNotAllocateAfterWarmUp) {
    BacktrackDomain d;
    Planner planner(d.domain, Planner::kDefaultDepth);
    htn::WorldState state(d.domain.symbols());
    state.set(d.x, Value::from_int(0));
    const htn::TaskId roots[] = {d.root};
    planner.plan(state, roots);
    const int64_t before = htn_test::allocation_count();
    planner.plan(state, roots);
    HTN_CHECK(htn_test::allocation_count() == before);
}

HTN_TEST(Domain_EmptyKeyName_IsInterned) {
    Domain domain;
    htn::KeyId key = -1;
    HTN_CHECK(domain.intern_key("", key) == Status::Ok && key == 0 && domain.key_name(key).empty());
}

HTN_TEST(Domain_EffectWithUnknownStringId_IsRejected) {
    Domain domain;
    htn::KeyId key = -1;
    domain.intern_key("name", key);
    htn::EffectSetId id = -1;
    const Status status = domain.add_effect_set(
        "Rename", 0, htn::EffectListBuilder(domain.symbols()).set(key, Value::from_string(0)), id);
    HTN_CHECK(status == Status::Argument && domain.last_error().argument == htn::ArgumentKind::Value);
}

HTN_TEST(Domain_DuplicateConstraintName_IsRejectedWithTheLibraryMessage) {
    Domain domain;
    htn::KeyId key = -1;
    domain.intern_key("x", key);
    constraint(domain, "Ready", key, htn::ConditionOp::Equal, Value::from_int(1));
    htn::ConstraintId id = -1;
    const Status status = domain.add_constraint("Ready", htn::ConditionListBuilder(domain.symbols()), id);
    HTN_CHECK(status == Status::Argument && domain.last_error().message == "Duplicate constraint name 'Ready'");
}

HTN_TEST(Domain_ConstraintAfterFreeze_IsFrozen) {
    Domain domain;
    domain.freeze();
    htn::ConstraintId id = -1;
    HTN_CHECK(domain.add_constraint("Late", htn::ConditionListBuilder(domain.symbols()), id) == Status::Frozen);
}

HTN_TEST(Domain_MethodConstraintOutsideTheLibrary_IsArgument) {
    Domain domain;
    htn::TaskId root = -1;
    htn::MethodId method = -1;
    domain.add_compound("r", root);
    domain.add_method(root, "r.m", method);
    HTN_CHECK(domain.add_method_constraint(method, 3) == Status::Argument);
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
    Domain domain;
    htn::KeyId x = -1;
    htn::TaskId write = -1, check = -1, root = -1;
    htn::MethodId method = -1;
    domain.intern_key("x", x);
    domain.add_primitive("write", write);
    domain.add_primitive("check", check);
    htn::EffectSetId sevens = -1;
    domain.add_opaque_effect_set("Sevens", 0, std::make_shared<WritesSeven>(x), htn::FreeLogicKind::Lambda, "", 0,
                                 sevens);
    domain.add_primitive_effect_set(write, sevens);
    domain.add_primitive_constraint(check,
                                    constraint(domain, "x is 7", x, htn::ConditionOp::Equal, Value::from_int(7)));
    domain.add_compound("r", root);
    domain.add_method(root, "r.m", method);
    domain.add_method_subtask(method, write);
    domain.add_method_subtask(method, check);
    domain.freeze();
    Planner planner(domain, Planner::kDefaultDepth);
    htn::WorldState state(domain.symbols());
    const htn::TaskId roots[] = {root};
    HTN_CHECK(planner.plan(state, roots) == Status::Ok && planner.tasks().size() == 2 && !state.has(x));
}

HTN_TEST(Planner_ConstraintWritingTheState_FailsWithTheCoreMessage) {
    Domain domain;
    htn::KeyId x = -1;
    htn::TaskId task = -1;
    domain.intern_key("x", x);
    domain.add_primitive("t", task);
    htn::ConstraintId sneaky = -1;
    domain.add_opaque_constraint("Sneaky", std::make_shared<Writes>(x), htn::FreeLogicKind::Class, "Game.Sneaky", 0,
                                 sneaky);
    domain.add_primitive_constraint(task, sneaky);
    domain.freeze();
    Planner planner(domain, Planner::kDefaultDepth);
    htn::WorldState state(domain.symbols());
    const htn::TaskId roots[] = {task};
    const Status status = planner.plan(state, roots);
    HTN_CHECK(status == Status::InvalidOperation && planner.last_error().element == task
              && planner.last_error().message
                     == "Free-logic constraint 'Sneaky' (class Game.Sneaky) changed the world state; constraints must "
                        "only read it.");
}
