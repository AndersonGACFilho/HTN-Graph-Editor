// Data conditions and effects over a world state, on raw structs (#60); the ports of the #9 and #10
// test classes are condition_tests.cpp, effect_tests.cpp and the files beside them.
#include <cstdint>
#include <limits>

#include "htn/conditions.hpp"
#include "htn/effects.hpp"
#include "htn/value.hpp"
#include "htn/world_state.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::Value;

namespace {

// One key, "gold" (id 0).
const htn::Symbols& gold() {
    static const htn::Symbols symbols = htn_test::symbols_with({"gold"});
    return symbols;
}

}  // namespace

HTN_TEST(Condition_MissingKey_IsNotSatisfied) {
    htn::WorldState state(gold());
    htn::ErrorInfo error;
    bool satisfied = true;
    const htn::Condition condition{0, htn::ConditionOp::Equal, Value::from_bool(false)};
    HTN_CHECK(htn::evaluate(condition, state, satisfied, error) == htn::Status::Ok && !satisfied);
}

HTN_TEST(Condition_OrderingOnBool_IsTypeError) {
    htn::WorldState state(gold());
    state.set(0, Value::from_bool(true));
    htn::ErrorInfo error;
    bool satisfied = false;
    const htn::Condition condition{0, htn::ConditionOp::Greater, Value::from_int(0)};
    HTN_CHECK(htn::evaluate(condition, state, satisfied, error) == htn::Status::Type);
}

HTN_TEST(Effect_AddOnMissingKeyWithoutDefault_IsMissingKey) {
    htn::WorldState state(gold());
    htn::ErrorInfo error;
    const htn::Effect effect{0, htn::EffectOp::Add, Value::from_int(1), false, Value()};
    HTN_CHECK(htn::apply(effect, state, error) == htn::Status::MissingKey);
}

HTN_TEST(Effect_AddOnMissingKeyWithDefault_StartsFromDefault) {
    htn::WorldState state(gold());
    htn::ErrorInfo error;
    const htn::Effect effect{0, htn::EffectOp::Add, Value::from_int(1), true, Value::from_int(10)};
    htn::apply(effect, state, error);
    HTN_CHECK(state.find(0)->as_int() == 11);
}

HTN_TEST(Effect_IntAddOverflow_IsOverflow) {
    htn::WorldState state(gold());
    state.set(0, Value::from_int(INT64_MAX));
    htn::ErrorInfo error;
    const htn::Effect effect{0, htn::EffectOp::Add, Value::from_int(1), false, Value()};
    HTN_CHECK(htn::apply(effect, state, error) == htn::Status::Overflow);
}

HTN_TEST(Effect_IntMinusFloat_IsFloat) {
    htn::WorldState state(gold());
    state.set(0, Value::from_int(3));
    htn::ErrorInfo error;
    const htn::Effect effect{0, htn::EffectOp::Subtract, Value::from_float(0.5), false, Value()};
    htn::apply(effect, state, error);
    HTN_CHECK(state.find(0)->kind() == htn::ValueKind::Float && state.find(0)->as_float() == 2.5);
}

HTN_TEST(Effect_MultiplyTwoInts_WritesTheProduct) {
    htn::WorldState state(gold());
    state.set(0, Value::from_int(6));
    htn::ErrorInfo error;
    const htn::Effect effect{0, htn::EffectOp::Multiply, Value::from_int(7), false, Value()};
    htn::apply(effect, state, error);
    HTN_CHECK(state.find(0)->strict_equals(Value::from_int(42)));
}

HTN_TEST(Effect_NotOnTrue_WritesFalse) {
    htn::WorldState state(gold());
    state.set(0, Value::from_bool(true));
    htn::ErrorInfo error;
    const htn::Effect effect{0, htn::EffectOp::Not, Value(), false, Value()};
    htn::apply(effect, state, error);
    HTN_CHECK(state.find(0)->strict_equals(Value::from_bool(false)));
}

HTN_TEST(Effect_DivideByZero_LeavesTheStateUnchanged) {
    htn::WorldState state(gold());
    state.set(0, Value::from_int(6));
    htn::ErrorInfo error;
    const htn::Effect effect{0, htn::EffectOp::Divide, Value::from_int(0), false, Value()};
    const htn::Status status = htn::apply(effect, state, error);
    HTN_CHECK(status == htn::Status::DivideByZero && error.key == 0 && state.version() == 1);
}

HTN_TEST(Effect_AddOnMissingKeyWithoutDefault_UsesTheCSharpMessage) {
    htn::WorldState state(gold());
    htn::ErrorInfo error;
    const htn::Effect effect{0, htn::EffectOp::Add, Value::from_int(1), false, Value()};
    htn::apply(effect, state, error);
    HTN_CHECK(error.message == "Cannot apply operator '+' to missing world state key 'gold' without a Default.");
}

HTN_TEST(Condition_OrderingOnBool_HasTheKeyAndMessage) {
    htn::WorldState state(gold());
    state.set(0, Value::from_bool(true));
    htn::ErrorInfo error;
    bool satisfied = false;
    const htn::Condition condition{0, htn::ConditionOp::Greater, Value::from_int(0)};
    htn::evaluate(condition, state, satisfied, error);
    HTN_CHECK(error.key == 0
              && error.message == "Condition 'gold > 0': Operator '>' requires numeric values. Got Bool and Int.");
}
