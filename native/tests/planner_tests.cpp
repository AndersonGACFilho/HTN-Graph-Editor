#include <memory>
#include <vector>

#include "htn/domain.hpp"
#include "htn/planner.hpp"
#include "allocation_counter.hpp"
#include "test_framework.hpp"

using htn::Condition;
using htn::ConditionOp;
using htn::Domain;
using htn::Effect;
using htn::EffectOp;
using htn::Planner;
using htn::Status;
using htn::Value;

namespace {

// Free logic that returns a fixed result and counts its calls.
class FixedFreeLogic final : public htn::FreeLogic {
public:
    FixedFreeLogic(int32_t result, int* calls) : result_(result), calls_(calls) {}

    int32_t check(const htn::WorldState&, void*) const override {
        ++*calls_;
        return result_;
    }

private:
    int32_t result_;
    int* calls_;
};

// Domain: root `r` with methods r.first [deep, fails at its second step] and r.second [b].
// `a` writes x = 1 and always plans; `never` requires x = 2; `b` requires x missing.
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
        domain.add_primitive_effect(a, Effect{x, EffectOp::Set, Value::from_int(1), false, Value()});
        domain.add_primitive_condition(never, Condition{x, ConditionOp::Equal, Value::from_int(2)});
        domain.add_primitive_condition(b, Condition{x, ConditionOp::NotEqual, Value::from_int(1)});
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
    other.add_method_free_logic(gated, std::make_unique<FixedFreeLogic>(0, &calls));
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
    domain.add_method_free_logic(gated, std::make_unique<FixedFreeLogic>(-7, &calls));
    domain.freeze();
    Planner planner(domain, Planner::kDefaultDepth);
    htn::WorldState state(domain.symbols());
    const htn::TaskId roots[] = {root};
    const Status status = planner.plan(state, roots);
    HTN_CHECK(status == Status::Callback && planner.last_error().a == -7 && planner.last_error().element == gated);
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
    htn::TaskId task = -1;
    domain.intern_key("name", key);
    domain.add_primitive("rename", task);
    const htn::Effect effect{key, htn::EffectOp::Set, Value::from_string(0), false, Value()};
    HTN_CHECK(domain.add_primitive_effect(task, effect) == Status::Argument);
}
