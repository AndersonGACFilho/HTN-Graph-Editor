// Port of HtnGraph.Tests.Conditions.ConstraintEvaluationTests (#9). A constraint list is a library
// and constraint ids; an id the library does not hold stands for C#'s null element.
#include <cstdint>
#include <string>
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
using htn_test::named;

namespace {

// Keys a (0), b (1), x (2), y (3).
const htn::Symbols& symbols() {
    static const htn::Symbols value = htn_test::symbols_with({"a", "b", "x", "y"});
    return value;
}

constexpr htn::KeyId kA = 0;
constexpr htn::KeyId kB = 1;
constexpr htn::KeyId kX = 2;
constexpr htn::KeyId kY = 3;

htn::ConditionListBuilder builder() { return htn::ConditionListBuilder(symbols()); }

// Rule 12: [A: {x = 1, y = 2}, B: {x = 3}].
ConstraintLibrary rule_twelve() {
    return htn_test::library_of(named("A", builder().is(kX, i(1)).is(kY, i(2))), named("B", builder().is(kX, i(3))));
}

const std::vector<ConstraintId> kBoth = {0, 1};

std::vector<std::string> keys(const ConstraintLibrary& library, const WorldState& state) {
    std::vector<htn::KeyId> ids;
    htn::ErrorInfo error;
    htn::find_unsatisfied_keys(library, kBoth, state, nullptr, ids, error);
    std::vector<std::string> names;
    for (const htn::KeyId id : ids) {
        names.emplace_back(symbols().keys.text(id));
    }
    return names;
}

}  // namespace

HTN_TEST(AreSatisfied_EmptyList_ReturnsTrue) {
    const ConstraintLibrary library;
    bool satisfied = false;
    htn::ErrorInfo error;
    htn::are_satisfied(library, {}, WorldState(symbols()), nullptr, satisfied, error);
    HTN_CHECK(satisfied);
}

HTN_TEST(AreSatisfied_SecondConstraintFails_ReturnsFalse) {
    const ConstraintLibrary library =
        htn_test::library_of(named("A", builder().is(kA, i(1))), named("B", builder().is(kB, i(2))));
    WorldState state(symbols());
    state.set(kA, i(1));
    state.set(kB, i(3));
    bool satisfied = true;
    htn::ErrorInfo error;
    const Status status = htn::are_satisfied(library, kBoth, state, nullptr, satisfied, error);
    HTN_CHECK(status == Status::Ok && !satisfied);
}

HTN_TEST(FindUnsatisfied_TwoConstraints_KeepsConstraintOrder) {
    const ConstraintLibrary library =
        htn_test::library_of(named("First", builder().is(kA, i(1))), named("Second", builder().is(kB, i(2))));
    std::vector<htn::Unsatisfied> entries;
    htn::ErrorInfo error;
    htn::find_unsatisfied(library, kBoth, WorldState(symbols()), nullptr, entries, error);
    std::vector<std::string> names;
    for (const htn::Unsatisfied& entry : entries) {
        names.push_back(library.at(entry.constraint).name());
    }
    HTN_CHECK(names == (std::vector<std::string>{"First", "Second"}));
}

HTN_TEST(FindUnsatisfiedKeys_MissingKey_ReturnsKey) {
    WorldState state(symbols());
    state.set(kY, i(2));
    HTN_CHECK(keys(rule_twelve(), state) == (std::vector<std::string>{"x"}));
}

HTN_TEST(FindUnsatisfiedKeys_DuplicateKeyAcrossConstraints_ReturnsItOnce) {
    WorldState state(symbols());
    state.set(kX, i(5));
    state.set(kY, i(0));
    HTN_CHECK(keys(rule_twelve(), state) == (std::vector<std::string>{"x", "y"}));
}

HTN_TEST(AreSatisfied_SatisfiedList_DoesNotAllocate) {
    const ConstraintLibrary library =
        htn_test::library_of(named("A", builder().is(kA, i(1))), named("B", builder().greater(kB, i(0))));
    WorldState state(symbols());
    state.set(kA, i(1));
    state.set(kB, i(2));
    bool satisfied = false;
    htn::ErrorInfo error;
    htn::are_satisfied(library, kBoth, state, nullptr, satisfied, error);
    const int64_t before = htn_test::allocation_count();
    htn::are_satisfied(library, kBoth, state, nullptr, satisfied, error);
    HTN_CHECK(htn_test::allocation_count() == before && satisfied);
}

HTN_TEST(AreSatisfied_IdOutsideTheLibrary_IsArgumentNamingIt) {
    const ConstraintLibrary library = rule_twelve();
    const std::vector<ConstraintId> ids = {0, 7};
    WorldState state(symbols());
    state.set(kX, i(1));
    state.set(kY, i(2));
    bool satisfied = false;
    htn::ErrorInfo error;
    const Status status = htn::are_satisfied(library, ids, state, nullptr, satisfied, error);
    HTN_CHECK(status == Status::Argument && error.group == 7 && error.group_kind == htn::GroupKind::Constraint);
}

HTN_TEST(FindUnsatisfied_TypeError_NamesTheConstraint) {
    const ConstraintLibrary library =
        htn_test::library_of(named("A", builder().is(kA, i(1))), named("B", builder().greater(kB, i(0))));
    WorldState state(symbols());
    state.set(kB, htn_test::b(true));
    std::vector<htn::Unsatisfied> entries;
    htn::ErrorInfo error;
    const Status status = htn::find_unsatisfied(library, kBoth, state, nullptr, entries, error);
    HTN_CHECK(status == Status::Type && error.group == 1 && error.key == kB);
}
