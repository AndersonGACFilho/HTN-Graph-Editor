// Port of HtnGraph.Tests.Conditions.FreeLogicConstraintTests (#59). Free logic is a
// htn::ConstraintLogic; a negative answer stands for an exception of the C# logic (Callback, its
// code kept), and the engine adapters rethrow the exception itself. Not ported: the caller-capture
// cases (the C# compiler fills the file and line; native callers pass them) and
// FromClass_NameChangedAfterWrapping (a C# property read once; the native name is passed by value).
#include <memory>
#include <string>
#include <vector>

#include "htn/constraints.hpp"
#include "htn/world_state.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::Constraint;
using htn::FreeLogicKind;
using htn::Status;
using htn::WorldState;
using htn_test::custom;
using htn_test::FixedCheck;

namespace {

// Keys x (0), Health (1).
const htn::Symbols& symbols() {
    static const htn::Symbols value = htn_test::symbols_with({"x", "Health"});
    return value;
}

constexpr htn::KeyId kX = 0;
constexpr htn::KeyId kHealth = 1;

std::shared_ptr<const htn::ConstraintLogic> always() { return std::make_shared<FixedCheck>(1); }

std::shared_ptr<const htn::ConstraintLogic> never() { return std::make_shared<FixedCheck>(0); }

// Logic that writes through a cast, as C#'s `((WorldState)s).Set("x", 1)` does.
class SneakyCheck final : public htn::ConstraintLogic {
public:
    int32_t check(const WorldState& state, void*) const override {
        const_cast<WorldState&>(state).set(kX, htn::Value::from_int(1));
        return 1;
    }

    bool equals(const htn::ConstraintLogic& other) const override { return &other == this; }
};

// Logic that records the state and context it received.
class RecordingCheck final : public htn::ConstraintLogic {
public:
    int32_t check(const WorldState& state, void* context) const override {
        *static_cast<const WorldState**>(context) = &state;
        return 1;
    }

    bool equals(const htn::ConstraintLogic& other) const override { return &other == this; }
};

Constraint from_class(std::string_view name, std::string_view type) {
    Constraint out;
    htn::ErrorInfo error;
    Constraint::make_opaque(name, always(), FreeLogicKind::Class, type, 0, out, error);
    return out;
}

struct Satisfied {
    Status status = Status::Ok;
    bool satisfied = false;
    htn::ErrorInfo error;
};

Satisfied is_satisfied(const Constraint& constraint, const WorldState& state, void* context = nullptr) {
    Satisfied out;
    out.status = constraint.is_satisfied(state, context, out.satisfied, out.error);
    return out;
}

std::vector<htn::Unsatisfied> find_unsatisfied(const Constraint& constraint, const WorldState& state) {
    std::vector<htn::Unsatisfied> entries;
    htn::ErrorInfo error;
    constraint.find_unsatisfied(0, state, nullptr, entries, error);
    return entries;
}

}  // namespace

HTN_TEST(Custom_BlankName_ThrowsArgumentException) {
    Constraint out;
    htn::ErrorInfo error;
    const Status status = Constraint::make_opaque(" ", always(), FreeLogicKind::Lambda, "", 0, out, error);
    HTN_CHECK(status == Status::Argument && error.argument == htn::ArgumentKind::Name
              && error.message == "Constraint name must not be empty");
}

HTN_TEST(Custom_NullCheck_ThrowsArgumentNullException) {
    Constraint out;
    htn::ErrorInfo error;
    HTN_CHECK(Constraint::make_opaque("x", nullptr, FreeLogicKind::Lambda, "", 0, out, error) == Status::Argument);
}

HTN_TEST(Custom_Always_IsOpaque) { HTN_CHECK(custom("x", always()).is_opaque()); }

HTN_TEST(Custom_Always_HasNoConditions) { HTN_CHECK(custom("x", always()).conditions().empty()); }

HTN_TEST(FromClass_Instance_UsesInstanceName) {
    HTN_CHECK(from_class("Low Health", "HtnGraph.Tests.LowHealth").name() == "Low Health");
}

HTN_TEST(FromClass_BlankName_ThrowsArgumentException) {
    Constraint out;
    htn::ErrorInfo error;
    const Status status =
        Constraint::make_opaque(" ", always(), FreeLogicKind::Class, "HtnGraph.Tests.BlankConstraint", 0, out, error);
    HTN_CHECK(status == Status::Argument && error.argument == htn::ArgumentKind::Logic
              && error.message == "Constraint class 'HtnGraph.Tests.BlankConstraint' has an empty Name");
}

HTN_TEST(FromClass_Instance_OriginNamesSubclass) {
    const Constraint constraint = from_class("Low Health", "HtnGraph.Tests.LowHealth");
    HTN_CHECK(constraint.origin().kind() == FreeLogicKind::Class
              && constraint.origin().logic_type() == "HtnGraph.Tests.LowHealth");
}

HTN_TEST(IsSatisfied_CheckReturnsTrue_ReturnsTrue) {
    HTN_CHECK(is_satisfied(custom("x", always()), WorldState(symbols())).satisfied);
}

HTN_TEST(IsSatisfied_CheckReturnsFalse_ReturnsFalse) {
    const Satisfied s = is_satisfied(custom("x", never()), WorldState(symbols()));
    HTN_CHECK(s.status == Status::Ok && !s.satisfied);
}

HTN_TEST(IsSatisfied_CheckReceivesSameState_IsTrue) {
    const WorldState state(symbols());
    const WorldState* received = nullptr;
    is_satisfied(custom("x", std::make_shared<RecordingCheck>()), state, &received);
    HTN_CHECK(received == &state);
}

HTN_TEST(IsSatisfied_CheckWritesThroughCast_ThrowsInvalidOperationException) {
    const Constraint constraint =
        custom("Sneaky", std::make_shared<SneakyCheck>(), "/src/FreeLogicConstraintTests.cs", 7);
    const Satisfied s = is_satisfied(constraint, WorldState(symbols()));
    HTN_CHECK(s.status == Status::InvalidOperation
              && s.error.message
                     == "Free-logic constraint 'Sneaky' (lambda at FreeLogicConstraintTests.cs:7) changed the world "
                        "state; constraints must only read it.");
}

HTN_TEST(IsSatisfied_CheckThrows_PropagatesSameException) {
    const Satisfied s = is_satisfied(custom("x", std::make_shared<FixedCheck>(-5)), WorldState(symbols()));
    HTN_CHECK(s.status == Status::Callback && s.error.a == -5);
}

HTN_TEST(FindUnsatisfied_FailingCustom_ReturnsOneOpaqueEntry) {
    const std::vector<htn::Unsatisfied> entries = find_unsatisfied(custom("x", never()), WorldState(symbols()));
    HTN_CHECK(entries.size() == 1 && entries[0].is_opaque());
}

HTN_TEST(FindUnsatisfied_FailingCustom_EntryHasNullCondition) {
    HTN_CHECK(find_unsatisfied(custom("x", never()), WorldState(symbols()))[0].condition == -1);
}

HTN_TEST(FindUnsatisfied_HoldingCustom_ReturnsEmpty) {
    HTN_CHECK(find_unsatisfied(custom("x", always()), WorldState(symbols())).empty());
}

HTN_TEST(Equals_CustomAndDataSameName_IsFalse) {
    Constraint data;
    htn::ErrorInfo error;
    Constraint::make("x", {}, data, error);
    HTN_CHECK(!custom("x", always()).equals(data));
}

HTN_TEST(Equals_SameDelegateSameName_IsTrue) {
    const auto shared = always();
    HTN_CHECK(custom("x", shared).equals(custom("x", shared)));
}

HTN_TEST(Equals_TwoCapturingLambdasSameName_IsFalse) {
    HTN_CHECK(!custom("Health Below", std::make_shared<htn_test::BelowCheck>(kHealth, 20.0))
                   .equals(custom("Health Below", std::make_shared<htn_test::BelowCheck>(kHealth, 50.0))));
}

HTN_TEST(Equals_TwoInstancesSameClass_IsTrue) {
    Constraint first;
    Constraint second;
    htn::ErrorInfo error;
    Constraint::make_opaque("Low Health", std::make_shared<htn_test::BelowCheck>(kHealth, 30.0), FreeLogicKind::Class,
                            "Game.LowHealth", 0, first, error);
    Constraint::make_opaque("Low Health", std::make_shared<htn_test::BelowCheck>(kHealth, 30.0), FreeLogicKind::Class,
                            "Game.LowHealth", 0, second, error);
    HTN_CHECK(first.equals(second));
}

HTN_TEST(Equals_SubclassOverridingEquals_UsesOverride) {
    Constraint first;
    Constraint second;
    htn::ErrorInfo error;
    Constraint::make_opaque("Health Below", std::make_shared<htn_test::BelowCheck>(kHealth, 20.0), FreeLogicKind::Class,
                            "Game.HealthBelow", 0, first, error);
    Constraint::make_opaque("Health Below", std::make_shared<htn_test::BelowCheck>(kHealth, 50.0), FreeLogicKind::Class,
                            "Game.HealthBelow", 0, second, error);
    HTN_CHECK(!first.equals(second));
}

HTN_TEST(Custom_NegativeLine_IsArgumentAfterTheName) {
    Constraint out;
    htn::ErrorInfo error;
    const Status status = Constraint::make_opaque("x", always(), FreeLogicKind::Lambda, "Domain.cs", -2, out, error);
    HTN_CHECK(status == Status::Argument && error.argument == htn::ArgumentKind::SourceLine && error.a == -2);
}

HTN_TEST(Custom_NameWithSpaces_IsTrimmed) { HTN_CHECK(custom("  Has A or B ", always()).name() == "Has A or B"); }
