// Port of HtnGraph.Tests.Effects.EffectListBuilderTests (#10). Not ported: AddEffect_Null (C#-only
// API). C# Not is negate(). The last cases cover the native builder's first-failure rule.
#include <vector>

#include "htn/effects.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::EffectListBuilder;
using htn::EffectOp;
using htn::Status;
using htn_test::b;
using htn_test::i;

namespace {

// Keys a (0), b (1), Ammo (2).
const htn::Symbols& symbols() {
    static const htn::Symbols value = htn_test::symbols_with({"a", "b", "Ammo"});
    return value;
}

constexpr htn::KeyId kA = 0;
constexpr htn::KeyId kB = 1;
constexpr htn::KeyId kAmmo = 2;

// The operator of the only effect the builder holds, or -1.
int32_t single_operator(const EffectListBuilder& builder) {
    return builder.effects().size() == 1 ? static_cast<int32_t>(builder.effects()[0].op) : -1;
}

constexpr int32_t code(EffectOp op) { return static_cast<int32_t>(op); }

}  // namespace

HTN_TEST(Set_Called_AddsSetEffect) {
    HTN_CHECK(single_operator(EffectListBuilder(symbols()).set(kA, i(1))) == code(EffectOp::Set));
}

HTN_TEST(Add_Called_AddsAddEffect) {
    HTN_CHECK(single_operator(EffectListBuilder(symbols()).add(kA, i(1))) == code(EffectOp::Add));
}

HTN_TEST(Subtract_Called_AddsSubtractEffect) {
    HTN_CHECK(single_operator(EffectListBuilder(symbols()).subtract(kA, i(1))) == code(EffectOp::Subtract));
}

HTN_TEST(Multiply_Called_AddsMultiplyEffect) {
    HTN_CHECK(single_operator(EffectListBuilder(symbols()).multiply(kA, i(2))) == code(EffectOp::Multiply));
}

HTN_TEST(Divide_Called_AddsDivideEffect) {
    HTN_CHECK(single_operator(EffectListBuilder(symbols()).divide(kA, i(2))) == code(EffectOp::Divide));
}

HTN_TEST(Modulo_Called_AddsModuloEffect) {
    HTN_CHECK(single_operator(EffectListBuilder(symbols()).modulo(kA, i(2))) == code(EffectOp::Modulo));
}

HTN_TEST(Power_Called_AddsPowerEffect) {
    HTN_CHECK(single_operator(EffectListBuilder(symbols()).power(kA, i(2))) == code(EffectOp::Power));
}

HTN_TEST(FloorDivide_Called_AddsFloorDivideEffect) {
    HTN_CHECK(single_operator(EffectListBuilder(symbols()).floor_divide(kA, i(2))) == code(EffectOp::FloorDivide));
}

HTN_TEST(Not_Called_AddsNotEffect) {
    HTN_CHECK(single_operator(EffectListBuilder(symbols()).negate(kA)) == code(EffectOp::Not));
}

HTN_TEST(Add_WithDefault_StoresDefault) {
    EffectListBuilder builder(symbols());
    builder.add(kAmmo, i(-1), i(10));
    HTN_CHECK(builder.effects().size() == 1 && builder.effects()[0].has_default
              && builder.effects()[0].default_value.strict_equals(i(10)));
}

HTN_TEST(ToList_LaterAddition_DoesNotChangeSnapshot) {
    EffectListBuilder builder(symbols());
    builder.set(kA, i(1));
    const std::vector<htn::Effect> snapshot = builder.to_list();
    builder.set(kB, i(2));
    HTN_CHECK(snapshot.size() == 1);
}

HTN_TEST(Append_AfterAFailure_IsIgnored) {
    EffectListBuilder builder(symbols());
    builder.set(kA, i(1)).add(kA, b(true)).set(kB, i(2));
    HTN_CHECK(builder.status() == Status::Type && builder.effects().size() == 1);
}

HTN_TEST(AddEffect_ExistingEffect_AddsIt) {
    EffectListBuilder source(symbols());
    source.subtract(kAmmo, i(1), i(10));
    EffectListBuilder builder(symbols());
    builder.add_effect(source.effects()[0]);
    HTN_CHECK(builder.effects().size() == 1 && htn::equals(builder.effects()[0], source.effects()[0]));
}
