// Port of HtnGraph.Tests.World.OperatorSymbolsTests (#7). Not ported, as #60 lists:
// TryParseCondition_Null (a string_view is never null). ToSymbol_UndefinedOperator reads as the
// empty symbol the core returns.
#include "htn/operators.hpp"
#include "test_framework.hpp"

using htn::ConditionOp;
using htn::EffectOp;

HTN_TEST(ToSymbol_FloorDivide_ReturnsDoubleSlash) { HTN_CHECK(htn::to_symbol(EffectOp::FloorDivide) == "//"); }

HTN_TEST(ToSymbol_Not_ReturnsNot) { HTN_CHECK(htn::to_symbol(EffectOp::Not) == "not"); }

HTN_TEST(ToSymbol_NotEqual_ReturnsBangEquals) { HTN_CHECK(htn::to_symbol(ConditionOp::NotEqual) == "!="); }

HTN_TEST(TryParseEffect_DoubleStar_ReturnsPower) {
    EffectOp op = EffectOp::Set;
    HTN_CHECK(htn::try_parse_effect("**", op) && op == EffectOp::Power);
}

HTN_TEST(TryParseCondition_Plus_ReturnsFalse) {
    ConditionOp op = ConditionOp::Less;
    HTN_CHECK(!htn::try_parse_condition("+", op) && op == ConditionOp::Equal);
}

HTN_TEST(ToSymbol_UndefinedOperator_ThrowsArgumentOutOfRangeException) {
    HTN_CHECK(htn::to_symbol(static_cast<EffectOp>(99)).empty()
              && htn::to_symbol(static_cast<ConditionOp>(-1)).empty());
}

HTN_TEST(ToSymbol_EveryOperator_RoundTripsThroughTryParse) {
    bool round_trips = true;
    for (int32_t k = 0; k <= static_cast<int32_t>(EffectOp::Not); ++k) {
        EffectOp parsed = EffectOp::Set;
        round_trips = round_trips && htn::try_parse_effect(htn::to_symbol(static_cast<EffectOp>(k)), parsed)
                      && parsed == static_cast<EffectOp>(k);
    }
    for (int32_t k = 0; k <= static_cast<int32_t>(ConditionOp::LessOrEqual); ++k) {
        ConditionOp parsed = ConditionOp::Equal;
        round_trips = round_trips && htn::try_parse_condition(htn::to_symbol(static_cast<ConditionOp>(k)), parsed)
                      && parsed == static_cast<ConditionOp>(k);
    }
    HTN_CHECK(round_trips);
}
