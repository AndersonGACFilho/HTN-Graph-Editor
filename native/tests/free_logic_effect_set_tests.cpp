// Port of HtnGraph.Tests.Effects.FreeLogicEffectSetTests (#59). Free logic is a htn::EffectLogic; a
// negative answer stands for an exception of the C# logic. Not ported: Custom_CalledWithoutLocation
// (the C# compiler fills the line; native callers pass it).
#include <memory>
#include <string>

#include "htn/effects.hpp"
#include "htn/world_state.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::EffectSet;
using htn::EffectType;
using htn::FreeLogicKind;
using htn::Status;
using htn::WorldState;
using htn_test::custom;

namespace {

// Keys HasC (0), a (1).
const htn::Symbols& symbols() {
    static const htn::Symbols value = htn_test::symbols_with({"HasC", "a"});
    return value;
}

constexpr htn::KeyId kHasC = 0;
constexpr htn::KeyId kA = 1;

// Logic that writes `key = true` and then answers `result` (negative: C#'s logic throwing after the write).
class WriteThenAnswer final : public htn::EffectLogic {
public:
    WriteThenAnswer(htn::KeyId key, int32_t result) : key_(key), result_(result) {}

    int32_t apply(WorldState& state, void*) const override {
        state.set(key_, htn::Value::from_bool(true));
        return result_;
    }

    bool equals(const htn::EffectLogic& other) const override { return &other == this; }

private:
    htn::KeyId key_;
    int32_t result_;
};

// Logic that opens a trial and leaves it open (C#'s `s => s.BeginTrial()`).
class OpensTrial final : public htn::EffectLogic {
public:
    int32_t apply(WorldState& state, void*) const override {
        state.begin_trial();
        return 0;
    }

    bool equals(const htn::EffectLogic& other) const override { return &other == this; }
};

// Logic standing for a class instance: equal to another of the same name and type, as EffectBase.Equals.
class Typed final : public htn::EffectLogic {
public:
    explicit Typed(EffectType type) : type_(type) {}

    int32_t apply(WorldState& state, void*) const override {
        state.set(kA, htn::Value::from_bool(true));
        return 0;
    }

    bool equals(const htn::EffectLogic& other) const override {
        const auto* same = dynamic_cast<const Typed*>(&other);
        return same != nullptr && same->type_ == type_;
    }

private:
    EffectType type_;
};

std::shared_ptr<const htn::EffectLogic> sets_has_c() { return std::make_shared<WriteThenAnswer>(kHasC, 0); }

struct Made {
    Status status = Status::Ok;
    EffectSet effect_set;
    htn::ErrorInfo error;
};

Made from_class(std::string_view name, int32_t type, std::shared_ptr<const htn::EffectLogic> logic) {
    Made made;
    made.status = EffectSet::make_opaque(name, type, std::move(logic), FreeLogicKind::Class, "HtnGraph.Tests.Heal", 0,
                                         made.effect_set, made.error);
    return made;
}

Made custom_made(std::string_view name, int32_t type, std::shared_ptr<const htn::EffectLogic> logic) {
    Made made;
    made.status = EffectSet::make_opaque(name, type, std::move(logic), FreeLogicKind::Lambda, "/src/Domain.cs", 42,
                                         made.effect_set, made.error);
    return made;
}

struct Applied {
    Status status = Status::Ok;
    htn::ErrorInfo error;
};

Applied apply(const EffectSet& effect_set, WorldState& state) {
    Applied applied;
    applied.status = effect_set.apply(state, nullptr, applied.error);
    return applied;
}

}  // namespace

HTN_TEST(Custom_UndefinedType_ThrowsArgumentOutOfRangeException) {
    const Made made = custom_made("x", 9, sets_has_c());
    HTN_CHECK(made.status == Status::Argument && made.error.argument == htn::ArgumentKind::Type && made.error.a == 9);
}

HTN_TEST(Custom_NullApply_ThrowsArgumentNullException) {
    HTN_CHECK(custom_made("x", static_cast<int32_t>(EffectType::PlanOnly), nullptr).status == Status::Argument);
}

HTN_TEST(Custom_Always_IsOpaque) { HTN_CHECK(custom("x", EffectType::PlanOnly, sets_has_c()).is_opaque()); }

HTN_TEST(FromClass_Instance_UsesInstanceType) {
    const Made made = from_class("Heal", static_cast<int32_t>(EffectType::PlanAndExecute),
                                 std::make_shared<Typed>(EffectType::PlanAndExecute));
    HTN_CHECK(made.effect_set.type() == EffectType::PlanAndExecute);
}

HTN_TEST(FromClass_UndefinedType_ThrowsArgumentOutOfRangeException) {
    const Made made = from_class("Typed", 9, std::make_shared<Typed>(EffectType::PlanOnly));
    HTN_CHECK(made.status == Status::Argument && made.error.argument == htn::ArgumentKind::Type);
}

HTN_TEST(Apply_CustomSetsKey_WritesKey) {
    WorldState state(symbols());
    apply(custom("Has C", EffectType::PlanOnly, sets_has_c()), state);
    HTN_CHECK(state.find(kHasC) != nullptr && state.find(kHasC)->strict_equals(htn::Value::from_bool(true)));
}

HTN_TEST(Apply_InsideRolledBackTrial_RestoresState) {
    WorldState state(symbols());
    {
        const htn::Trial trial(state);
        apply(custom("Has C", EffectType::PlanOnly, sets_has_c()), state);
    }
    HTN_CHECK(!state.has(kHasC));
}

HTN_TEST(Apply_LogicOpensTrial_ThrowsInvalidOperationException) {
    WorldState state(symbols());
    const EffectSet leaky = custom("Leaky", EffectType::PlanOnly, std::make_shared<OpensTrial>(), "/src/Domain.cs", 42);
    const Applied applied = apply(leaky, state);
    HTN_CHECK(applied.status == Status::InvalidOperation
              && applied.error.message
                     == "Free-logic effect set 'Leaky' (lambda at Domain.cs:42) changed the trial depth from 0 to 1; "
                        "effects must not open or close trials.");
}

HTN_TEST(Apply_LogicThrowsAfterWrite_KeepsWrite) {
    WorldState state(symbols());
    const Applied applied =
        apply(custom("Half", EffectType::PlanOnly, std::make_shared<WriteThenAnswer>(kA, -1)), state);
    HTN_CHECK(applied.status == Status::Callback && applied.error.a == -1 && state.has(kA));
}

HTN_TEST(AppliesAtExecution_PlanAndExecuteClass_IsTrue) {
    HTN_CHECK(from_class("Heal", static_cast<int32_t>(EffectType::PlanAndExecute),
                         std::make_shared<Typed>(EffectType::PlanAndExecute))
                  .effect_set.applies_at_execution());
}

HTN_TEST(Equals_TwoInstancesSameClassDifferentType_IsFalse) {
    const Made plan_only =
        from_class("Typed", static_cast<int32_t>(EffectType::PlanOnly), std::make_shared<Typed>(EffectType::PlanOnly));
    const Made both = from_class("Typed", static_cast<int32_t>(EffectType::PlanAndExecute),
                                 std::make_shared<Typed>(EffectType::PlanAndExecute));
    HTN_CHECK(!plan_only.effect_set.equals(both.effect_set));
}

HTN_TEST(FromClass_BlankName_IsArgumentNamingTheClass) {
    const Made made = from_class(" ", static_cast<int32_t>(EffectType::PlanOnly), sets_has_c());
    HTN_CHECK(made.status == Status::Argument && made.error.argument == htn::ArgumentKind::Logic
              && made.error.message == "Effect set class 'HtnGraph.Tests.Heal' has an empty Name");
}

HTN_TEST(Custom_BlankNameAndUndefinedType_ReportsTheName) {
    HTN_CHECK(custom_made(" ", 9, sets_has_c()).error.argument == htn::ArgumentKind::Name);
}
