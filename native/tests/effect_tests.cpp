// Port of HtnGraph.Tests.Effects.EffectTests (#10). Not ported: Constructor_NullKey (C#-only API).
#include <cstdint>
#include <optional>
#include <string>

#include "htn/effects.hpp"
#include "htn/world_state.hpp"
#include "allocation_counter.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::Effect;
using htn::EffectOp;
using htn::Status;
using htn::WorldState;
using htn_test::b;
using htn_test::f;
using htn_test::i;

namespace {

// Keys HasC (0), Ammo (1), WeaponReady (2), x (3), a (4), Gold (5), Name (6); literals "1" (0), "Bob" (1).
const htn::Symbols& symbols() {
    static const htn::Symbols value =
        htn_test::symbols_with({"HasC", "Ammo", "WeaponReady", "x", "a", "Gold", "Name"}, {"1", "Bob"});
    return value;
}

constexpr htn::KeyId kHasC = 0;
constexpr htn::KeyId kAmmo = 1;
constexpr htn::KeyId kWeaponReady = 2;
constexpr htn::KeyId kX = 3;
constexpr htn::KeyId kA = 4;
constexpr htn::KeyId kGold = 5;
constexpr htn::KeyId kName = 6;

Effect effect(htn::KeyId key, EffectOp op, const htn::Value& operand,
              const std::optional<htn::Value>& default_value = std::nullopt) {
    return htn_test::effect(symbols(), key, op, operand, default_value);
}

struct Made {
    Status status = Status::Ok;
    htn::ErrorInfo error;
};

Made make(htn::KeyId key, EffectOp op, const htn::Value& operand,
          const std::optional<htn::Value>& default_value = std::nullopt) {
    Made made;
    Effect out;
    made.status = htn::make_effect(symbols(), key, static_cast<int32_t>(op), operand, default_value, out, made.error);
    return made;
}

struct Applied {
    Status status = Status::Ok;
    htn::ErrorInfo error;
};

Applied apply(const Effect& e, WorldState& state) {
    Applied applied;
    applied.status = htn::apply(e, state, applied.error);
    return applied;
}

bool holds(const WorldState& state, htn::KeyId key, const htn::Value& expected) {
    const htn::Value* value = state.find(key);
    return value != nullptr && value->strict_equals(expected);
}

std::string text(const Effect& e) {
    std::string out;
    htn::append_text(out, e, symbols());
    return out;
}

}  // namespace

HTN_TEST(Apply_SetOnMissingKey_WritesValue) {
    WorldState state(symbols());
    apply(effect(kHasC, EffectOp::Set, b(true)), state);
    HTN_CHECK(holds(state, kHasC, b(true)));
}

HTN_TEST(Apply_SetOnExistingKey_Overwrites) {
    WorldState state(symbols());
    state.set(kHasC, b(false));
    apply(effect(kHasC, EffectOp::Set, b(true)), state);
    HTN_CHECK(holds(state, kHasC, b(true)));
}

HTN_TEST(Apply_AddOnExistingKey_AddsOperand) {
    WorldState state(symbols());
    state.set(kAmmo, i(3));
    apply(effect(kAmmo, EffectOp::Add, i(2)), state);
    HTN_CHECK(holds(state, kAmmo, i(5)));
}

HTN_TEST(Apply_AddOnMissingKeyWithDefault_StartsFromDefault) {
    WorldState state(symbols());
    apply(effect(kAmmo, EffectOp::Add, i(-1), i(10)), state);
    HTN_CHECK(holds(state, kAmmo, i(9)));
}

HTN_TEST(Apply_AddOnExistingKeyWithDefault_IgnoresDefault) {
    WorldState state(symbols());
    state.set(kAmmo, i(3));
    apply(effect(kAmmo, EffectOp::Add, i(-1), i(10)), state);
    HTN_CHECK(holds(state, kAmmo, i(2)));
}

HTN_TEST(Apply_AddOnMissingKeyWithoutDefault_ThrowsMissingWorldKeyException) {
    WorldState state(symbols());
    HTN_CHECK(apply(effect(kAmmo, EffectOp::Add, i(-1)), state).status == Status::MissingKey);
}

HTN_TEST(Apply_MissingKeyWithoutDefault_ExceptionNamesKey) {
    WorldState state(symbols());
    const Applied applied = apply(effect(kAmmo, EffectOp::Add, i(-1)), state);
    HTN_CHECK(applied.error.key == kAmmo
              && applied.error.message
                     == "Cannot apply operator '+' to missing world state key 'Ammo' without a Default.");
}

HTN_TEST(Apply_NotOnMissingKeyWithDefault_NegatesDefault) {
    WorldState state(symbols());
    apply(effect(kWeaponReady, EffectOp::Not, htn::Value(), b(true)), state);
    HTN_CHECK(holds(state, kWeaponReady, b(false)));
}

HTN_TEST(Apply_NotOnMissingKeyWithoutDefault_ThrowsMissingWorldKeyException) {
    WorldState state(symbols());
    HTN_CHECK(apply(effect(kWeaponReady, EffectOp::Not, htn::Value()), state).status == Status::MissingKey);
}

HTN_TEST(Apply_NotOnTrue_WritesFalse) {
    WorldState state(symbols());
    state.set(kWeaponReady, b(true));
    apply(effect(kWeaponReady, EffectOp::Not, htn::Value()), state);
    HTN_CHECK(holds(state, kWeaponReady, b(false)));
}

HTN_TEST(Apply_AddOnBoolKey_ThrowsWorldValueException) {
    WorldState state(symbols());
    state.set(kAmmo, b(true));
    HTN_CHECK(apply(effect(kAmmo, EffectOp::Add, i(1)), state).status == Status::Type);
}

HTN_TEST(Apply_AddOnBoolKey_LeavesStateUnchanged) {
    WorldState state(symbols());
    state.set(kAmmo, b(true));
    apply(effect(kAmmo, EffectOp::Add, i(1)), state);
    HTN_CHECK(holds(state, kAmmo, b(true)) && state.version() == 1);
}

HTN_TEST(Apply_FloorDivideOnNegativeKey_UsesFloorSemantics) {
    WorldState state(symbols());
    state.set(kX, i(-7));
    apply(effect(kX, EffectOp::FloorDivide, i(2)), state);
    HTN_CHECK(holds(state, kX, i(-4)));
}

HTN_TEST(Constructor_SetWithDefault_ThrowsArgumentException) {
    const Made made = make(kA, EffectOp::Set, i(1), i(2));
    HTN_CHECK(made.status == Status::Argument && made.error.argument == htn::ArgumentKind::Default
              && made.error.message == "Operator '=' does not use a Default (key 'a').");
}

HTN_TEST(Constructor_AddWithStringValue_ThrowsWorldValueException) {
    const Made made = make(kA, EffectOp::Add, htn::Value::from_string(0));
    HTN_CHECK(made.status == Status::Type
              && made.error.message == "Operator '+' requires a numeric value for key 'a'. Got String.");
}

HTN_TEST(Constructor_AddWithBoolDefault_ThrowsWorldValueException) {
    const Made made = make(kA, EffectOp::Add, i(1), b(true));
    HTN_CHECK(made.status == Status::Type
              && made.error.message == "Operator '+' requires a numeric value for key 'a'. Got Bool.");
}

HTN_TEST(Constructor_NotWithIntDefault_ThrowsWorldValueException) {
    const Made made = make(kA, EffectOp::Not, htn::Value(), i(1));
    HTN_CHECK(made.status == Status::Type
              && made.error.message == "Operator 'not' requires a Bool default for key 'a'. Got Int.");
}

HTN_TEST(Constructor_DivideByZeroValue_ThrowsArgumentException) {
    const Made made = make(kA, EffectOp::Divide, i(0));
    HTN_CHECK(made.status == Status::Argument && made.error.argument == htn::ArgumentKind::Value
              && made.error.message == "Operator '/' on key 'a' would divide by zero.");
}

HTN_TEST(Equals_SameFieldsDifferentDefault_IsFalse) {
    HTN_CHECK(!htn::equals(effect(kAmmo, EffectOp::Add, i(-1), i(10)), effect(kAmmo, EffectOp::Add, i(-1), i(5))));
}

HTN_TEST(ToString_AddWithDefault_ShowsDefault) {
    HTN_CHECK(text(effect(kAmmo, EffectOp::Subtract, i(1), i(10))) == "Ammo - 1 (default 10)");
}

HTN_TEST(ToString_Not_ShowsNotPrefix) {
    HTN_CHECK(text(effect(kWeaponReady, EffectOp::Not, htn::Value())) == "not WeaponReady");
}

HTN_TEST(Apply_ExistingIntKey_DoesNotAllocate) {
    const Effect add = effect(kAmmo, EffectOp::Add, i(1));
    WorldState state(symbols());
    state.set(kAmmo, i(3));
    apply(add, state);
    const int64_t before = htn_test::allocation_count();
    apply(add, state);
    HTN_CHECK(htn_test::allocation_count() == before);
}

HTN_TEST(Constructor_UndefinedOperator_IsArgumentWithTheOperator) {
    Effect out;
    htn::ErrorInfo error;
    const Status status = htn::make_effect(symbols(), kA, 12, i(1), std::nullopt, out, error);
    HTN_CHECK(status == Status::Argument && error.argument == htn::ArgumentKind::Operator && error.op == 12
              && error.message == "Invalid effect operator");
}

HTN_TEST(Constructor_ModuloAndFloorDivideByZero_AreArgument) {
    HTN_CHECK(make(kA, EffectOp::Modulo, i(0)).status == Status::Argument
              && make(kA, EffectOp::FloorDivide, f(-0.0)).status == Status::Argument
              && make(kA, EffectOp::Divide, f(0.5)).status == Status::Ok);
}

HTN_TEST(Apply_AddOnBoolKey_MessageNamesEffect) {
    WorldState state(symbols());
    state.set(kAmmo, b(true));
    HTN_CHECK(apply(effect(kAmmo, EffectOp::Add, i(1)), state).error.message
              == "Effect 'Ammo + 1': Operator '+' requires numeric values. Got Bool and Int.");
}

HTN_TEST(Apply_ZeroToANegativePower_KeepsTheDivideByZeroMessage) {
    WorldState state(symbols());
    state.set(kGold, i(0));
    const Applied applied = apply(effect(kGold, EffectOp::Power, i(-1)), state);
    HTN_CHECK(applied.status == Status::DivideByZero
              && applied.error.message == "Cannot raise zero to a negative power");
}

HTN_TEST(ToString_FloorDivideAndString_UseSpecSymbolsAndQuotes) {
    HTN_CHECK(text(effect(kGold, EffectOp::FloorDivide, i(2))) == "Gold // 2"
              && text(effect(kName, EffectOp::Set, htn::Value::from_string(1))) == "Name = \"Bob\""
              && text(effect(kHasC, EffectOp::Set, b(true))) == "HasC = true");
}
