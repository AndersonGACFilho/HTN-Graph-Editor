// Port of HtnGraph.Tests.Conditions.ConstraintEvaluationFreeLogicTests (#59).
#include <cstdint>
#include <memory>
#include <vector>

#include "htn/constraints.hpp"
#include "htn/world_state.hpp"
#include "allocation_counter.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::ConstraintId;
using htn::ConstraintLibrary;
using htn::Status;
using htn::WorldState;
using htn_test::i;

namespace {

// Key x (0).
const htn::Symbols& symbols() {
    static const htn::Symbols value = htn_test::symbols_with({"x"});
    return value;
}

constexpr htn::KeyId kX = 0;

const std::vector<ConstraintId> kBoth = {0, 1};

htn::Constraint x_is(int64_t value) {
    return htn_test::named("A", htn::ConditionListBuilder(symbols()).is(kX, i(value)));
}

// Rule 8: [A: {x = 1}, Has A or B: false].
ConstraintLibrary example() {
    return htn_test::library_of(x_is(1), htn_test::custom("Has A or B", std::make_shared<htn_test::FixedCheck>(0)));
}

// A state holding x = 1.
struct StateX1 {
    WorldState state{symbols()};
    StateX1() { state.set(kX, i(1)); }
};

// Logic C#'s `s => s.ContainsKey("x")`.
class HasX final : public htn::ConstraintLogic {
public:
    int32_t check(const WorldState& state, void*) const override { return state.has(kX) ? 1 : 0; }

    bool equals(const htn::ConstraintLogic& other) const override { return &other == this; }
};

}  // namespace

HTN_TEST(AreSatisfied_DataThenFailingCustom_ReturnsFalse) {
    bool satisfied = true;
    htn::ErrorInfo error;
    const Status status = htn::are_satisfied(example(), kBoth, StateX1().state, nullptr, satisfied, error);
    HTN_CHECK(status == Status::Ok && !satisfied);
}

HTN_TEST(AreSatisfied_FailingDataBeforeCustom_DoesNotCallCustom) {
    int calls = 0;
    const ConstraintLibrary library =
        htn_test::library_of(x_is(2), htn_test::custom("C", std::make_shared<htn_test::FixedCheck>(1, &calls)));
    bool satisfied = true;
    htn::ErrorInfo error;
    htn::are_satisfied(library, kBoth, StateX1().state, nullptr, satisfied, error);
    HTN_CHECK(calls == 0);
}

HTN_TEST(FindUnsatisfiedKeys_OnlyCustomFails_ReturnsEmpty) {
    std::vector<htn::KeyId> keys = {kX};
    htn::ErrorInfo error;
    const Status status = htn::find_unsatisfied_keys(example(), kBoth, StateX1().state, nullptr, keys, error);
    HTN_CHECK(status == Status::Ok && keys.empty());
}

HTN_TEST(FindUnsatisfied_OnlyCustomFails_ReturnsOneEntry) {
    std::vector<htn::Unsatisfied> entries;
    htn::ErrorInfo error;
    htn::find_unsatisfied(example(), kBoth, StateX1().state, nullptr, entries, error);
    HTN_CHECK(entries.size() == 1 && entries[0].constraint == 1 && entries[0].is_opaque());
}

HTN_TEST(AreSatisfied_NonAllocatingCustom_DoesNotAllocate) {
    const ConstraintLibrary library = htn_test::library_of(x_is(1), htn_test::custom("C", std::make_shared<HasX>()));
    const StateX1 x1;
    const WorldState& state = x1.state;
    bool satisfied = false;
    htn::ErrorInfo error;
    htn::are_satisfied(library, kBoth, state, nullptr, satisfied, error);
    const int64_t before = htn_test::allocation_count();
    htn::are_satisfied(library, kBoth, state, nullptr, satisfied, error);
    HTN_CHECK(htn_test::allocation_count() == before && satisfied);
}

HTN_TEST(AreSatisfied_FailingCallback_NamesTheConstraint) {
    const ConstraintLibrary library =
        htn_test::library_of(x_is(1), htn_test::custom("C", std::make_shared<htn_test::FixedCheck>(-4)));
    bool satisfied = true;
    htn::ErrorInfo error;
    const Status status = htn::are_satisfied(library, kBoth, StateX1().state, nullptr, satisfied, error);
    HTN_CHECK(status == Status::Callback && error.a == -4 && error.group == 1
              && error.group_kind == htn::GroupKind::Constraint);
}
