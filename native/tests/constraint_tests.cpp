// Port of HtnGraph.Tests.Conditions.ConstraintTests (#9). Not ported: Constructor_NullCondition and
// Named_NullDefine (C#-only API). The builder form is Constraint::make(name, builder); the last cases
// cover what the native builder adds (first failure kept) and the entry text of C#
// UnsatisfiedCondition.ToString.
#include <cstdint>
#include <string>
#include <vector>

#include "htn/conditions.hpp"
#include "htn/constraints.hpp"
#include "htn/world_state.hpp"
#include "allocation_counter.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::Constraint;
using htn::Status;
using htn::Unsatisfied;
using htn::WorldState;
using htn_test::b;
using htn_test::i;

namespace {

// Keys HasA (0), HasB (1), Missing (2), Flag (3), Health (4), Ammo (5), Reloading (6), Name (7);
// literal "Bob" (0).
const htn::Symbols& symbols() {
    static const htn::Symbols value =
        htn_test::symbols_with({"HasA", "HasB", "Missing", "Flag", "Health", "Ammo", "Reloading", "Name"}, {"Bob"});
    return value;
}

constexpr htn::KeyId kHasA = 0;
constexpr htn::KeyId kHasB = 1;
constexpr htn::KeyId kMissing = 2;
constexpr htn::KeyId kFlag = 3;
constexpr htn::KeyId kHealth = 4;
constexpr htn::KeyId kAmmo = 5;
constexpr htn::KeyId kReloading = 6;
constexpr htn::KeyId kName = 7;

htn::ConditionListBuilder builder() { return htn::ConditionListBuilder(symbols()); }

Constraint has_a_and_b() { return htn_test::named("Has A and B", builder().is(kHasA, b(true)).is(kHasB, b(true))); }

// "c": Missing = true, then Flag > 0 (a type error when Flag holds a Bool).
Constraint missing_then_flag() { return htn_test::named("c", builder().is(kMissing, b(true)).greater(kFlag, i(0))); }

struct Satisfied {
    Status status = Status::Ok;
    bool satisfied = false;
};

Satisfied is_satisfied(const Constraint& constraint, const WorldState& state) {
    Satisfied out;
    htn::ErrorInfo error;
    out.status = constraint.is_satisfied(state, nullptr, out.satisfied, error);
    return out;
}

struct Report {
    Status status = Status::Ok;
    std::vector<Unsatisfied> entries;
};

Report find_unsatisfied(const Constraint& constraint, const WorldState& state) {
    Report out;
    htn::ErrorInfo error;
    out.status = constraint.find_unsatisfied(0, state, nullptr, out.entries, error);
    return out;
}

std::string text(const Unsatisfied& entry, const Constraint& constraint, const WorldState& state) {
    std::string out;
    htn::append_text(out, entry, constraint, state);
    return out;
}

}  // namespace

HTN_TEST(Constructor_BlankName_ThrowsArgumentException) {
    Constraint constraint;
    htn::ErrorInfo error;
    const Status status = Constraint::make("   ", {}, constraint, error);
    HTN_CHECK(status == Status::Argument && error.argument == htn::ArgumentKind::Name
              && error.message == "Constraint name must not be empty");
}

HTN_TEST(Constructor_NameWithSpaces_IsTrimmed) {
    Constraint constraint;
    htn::ErrorInfo error;
    Constraint::make("  Has A  ", {}, constraint, error);
    HTN_CHECK(constraint.name() == "Has A");
}

HTN_TEST(IsSatisfied_NoConditions_ReturnsTrue) {
    Constraint always;
    htn::ErrorInfo error;
    Constraint::make("Always", {}, always, error);
    HTN_CHECK(is_satisfied(always, WorldState(symbols())).satisfied);
}

HTN_TEST(IsSatisfied_AllHold_ReturnsTrue) {
    WorldState state(symbols());
    state.set(kHasA, b(true));
    state.set(kHasB, b(true));
    HTN_CHECK(is_satisfied(has_a_and_b(), state).satisfied);
}

HTN_TEST(IsSatisfied_OneFails_ReturnsFalse) {
    WorldState state(symbols());
    state.set(kHasA, b(true));
    state.set(kHasB, b(false));
    const Satisfied s = is_satisfied(has_a_and_b(), state);
    HTN_CHECK(s.status == Status::Ok && !s.satisfied);
}

HTN_TEST(IsSatisfied_FirstFailsSecondWouldThrow_ReturnsFalse) {
    WorldState state(symbols());
    state.set(kFlag, b(true));
    const Satisfied s = is_satisfied(missing_then_flag(), state);
    HTN_CHECK(s.status == Status::Ok && !s.satisfied);
}

HTN_TEST(IsSatisfied_RangeOnSameKey_EvaluatesBoth) {
    WorldState state(symbols());
    state.set(kHealth, i(60));
    const Constraint hurt = htn_test::named("Hurt", builder().greater(kHealth, i(20)).less(kHealth, i(50)));
    const Satisfied s = is_satisfied(hurt, state);
    HTN_CHECK(s.status == Status::Ok && !s.satisfied);
}

HTN_TEST(FindUnsatisfied_TwoFail_ReturnsBothInOrder) {
    WorldState state(symbols());
    state.set(kHasA, b(false));
    const Constraint constraint = has_a_and_b();
    const Report report = find_unsatisfied(constraint, state);
    std::vector<htn::KeyId> keys;
    for (const Unsatisfied& entry : report.entries) {
        keys.push_back(constraint.conditions()[static_cast<std::size_t>(entry.condition)].key);
    }
    HTN_CHECK(keys == (std::vector<htn::KeyId>{kHasA, kHasB}));
}

HTN_TEST(FindUnsatisfied_MissingKey_ReportsKeyMissing) {
    WorldState state(symbols());
    state.set(kHasA, b(true));
    const Report report = find_unsatisfied(has_a_and_b(), state);
    HTN_CHECK(report.entries.size() == 1 && report.entries[0].is_key_missing());
}

HTN_TEST(FindUnsatisfied_PresentKey_ReportsActualValue) {
    WorldState state(symbols());
    state.set(kHasA, b(true));
    state.set(kHasB, b(false));
    const Report report = find_unsatisfied(has_a_and_b(), state);
    HTN_CHECK(report.entries.size() == 1 && report.entries[0].has_actual
              && report.entries[0].actual.strict_equals(b(false)));
}

HTN_TEST(FindUnsatisfied_LaterConditionTypeError_Throws) {
    WorldState state(symbols());
    state.set(kFlag, b(true));
    HTN_CHECK(find_unsatisfied(missing_then_flag(), state).status == Status::Type);
}

HTN_TEST(FindUnsatisfied_AllHold_ReturnsEmpty) {
    WorldState state(symbols());
    state.set(kHasA, b(true));
    state.set(kHasB, b(true));
    const Report report = find_unsatisfied(has_a_and_b(), state);
    HTN_CHECK(report.status == Status::Ok && report.entries.empty());
}

HTN_TEST(Named_TwoBuilderCalls_CreatesConditionsInOrder) {
    const Constraint constraint =
        htn_test::named("Can Shoot", builder().greater(kAmmo, i(0)).is_not(kReloading, b(true)));
    const auto conditions = constraint.conditions();
    HTN_CHECK(
        conditions.size() == 2
        && htn::equals(conditions[0], htn_test::condition(symbols(), kAmmo, htn::ConditionOp::Greater, i(0)))
        && htn::equals(conditions[1], htn_test::condition(symbols(), kReloading, htn::ConditionOp::NotEqual, b(true))));
}

HTN_TEST(Equals_SameNameSameConditions_IsTrue) { HTN_CHECK(has_a_and_b().equals(has_a_and_b())); }

HTN_TEST(Equals_SameNameDifferentOrder_IsFalse) {
    const Constraint reversed = htn_test::named("Has A and B", builder().is(kHasB, b(true)).is(kHasA, b(true)));
    HTN_CHECK(!has_a_and_b().equals(reversed));
}

HTN_TEST(IsSatisfied_SatisfiedConstraint_DoesNotAllocate) {
    const Constraint constraint = has_a_and_b();
    WorldState state(symbols());
    state.set(kHasA, b(true));
    state.set(kHasB, b(true));
    is_satisfied(constraint, state);
    const int64_t before = htn_test::allocation_count();
    is_satisfied(constraint, state);
    HTN_CHECK(htn_test::allocation_count() == before);
}

HTN_TEST(Named_FailedBuilder_ReturnsItsFirstFailure) {
    htn::ConditionListBuilder failed = builder();
    failed.is(kHasA, b(true)).greater(kAmmo, b(true)).less(kHealth, htn::Value::from_string(0));
    Constraint constraint;
    htn::ErrorInfo error;
    const Status status = Constraint::make("c", failed, constraint, error);
    HTN_CHECK(status == Status::Type
              && error.message == "Operator '>' requires a numeric expected value for key 'Ammo'. Got Bool.");
}

HTN_TEST(Named_FailedBuilderAndBlankName_ReportsTheBuilder) {
    htn::ConditionListBuilder failed = builder();
    failed.greater(kAmmo, b(true));
    Constraint constraint;
    htn::ErrorInfo error;
    HTN_CHECK(Constraint::make(" ", failed, constraint, error) == Status::Type);
}

HTN_TEST(UnsatisfiedText_PresentKey_ShowsTheActualValue) {
    WorldState state(symbols());
    state.set(kHasA, b(true));
    state.set(kHasB, b(false));
    const Constraint constraint = has_a_and_b();
    const Report report = find_unsatisfied(constraint, state);
    HTN_CHECK(text(report.entries[0], constraint, state) == "Has A and B: HasB = true (actual false)");
}

HTN_TEST(UnsatisfiedText_MissingKey_SaysMissing) {
    WorldState state(symbols());
    state.set(kHasA, b(true));
    const Constraint constraint = has_a_and_b();
    const Report report = find_unsatisfied(constraint, state);
    HTN_CHECK(text(report.entries[0], constraint, state) == "Has A and B: HasB = true (missing)");
}

HTN_TEST(UnsatisfiedText_StringActual_IsQuoted) {
    WorldState state(symbols());
    state.set_string(kName, "Al");
    const Constraint constraint = htn_test::named("Is Bob", builder().is(kName, htn::Value::from_string(0)));
    const Report report = find_unsatisfied(constraint, state);
    HTN_CHECK(text(report.entries[0], constraint, state) == "Is Bob: Name = \"Bob\" (actual \"Al\")");
}
