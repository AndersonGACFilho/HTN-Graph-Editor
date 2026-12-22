#include <cstdint>
#include <limits>

#include "htn/conditions.hpp"
#include "htn/value.hpp"
#include "htn/world_state.hpp"
#include "test_framework.hpp"

using htn::Value;

HTN_TEST(Value_IntAgainstEqualFloat_IsEqual) {
    HTN_CHECK(htn::values_equal(Value::from_int(1), Value::from_float(1.0)));
}

HTN_TEST(Value_BoolAgainstInt_IsNotEqual) {
    HTN_CHECK(!htn::values_equal(Value::from_bool(true), Value::from_int(1)));
}

HTN_TEST(Value_LargeIntAgainstRoundedFloat_OrdersExactly) {
    HTN_CHECK(htn::order_numbers(Value::from_int(9007199254740993), Value::from_float(9007199254740992.0))
              == htn::Ordering::Greater);
}

HTN_TEST(Value_NaN_IsUnordered) {
    const Value nan = Value::from_float(std::numeric_limits<double>::quiet_NaN());
    HTN_CHECK(htn::order_numbers(nan, Value::from_int(0)) == htn::Ordering::Unordered);
}

HTN_TEST(WorldState_RolledBackTrial_RestoresMissingKey) {
    htn::WorldState state(1);
    {
        htn::Trial trial(state);
        state.set(0, Value::from_int(3));
    }
    HTN_CHECK(!state.has(0));
}

HTN_TEST(WorldState_OuterRollback_UndoesCommittedInnerTrial) {
    htn::WorldState state(1);
    state.set(0, Value::from_int(1));
    {
        htn::Trial outer(state);
        {
            htn::Trial inner(state);
            state.set(0, Value::from_int(2));
            inner.commit();
        }
    }
    HTN_CHECK(state.find(0)->as_int() == 1);
}

HTN_TEST(WorldState_CommittedTrial_KeepsWrite) {
    htn::WorldState state(1);
    {
        htn::Trial trial(state);
        state.set(0, Value::from_bool(true));
        trial.commit();
    }
    HTN_CHECK(state.find(0)->as_bool());
}

HTN_TEST(WorldState_Set_BumpsVersion) {
    htn::WorldState state(1);
    const uint64_t before = state.version();
    state.set(0, Value::from_bool(true));
    HTN_CHECK(state.version() == before + 1);
}

HTN_TEST(Condition_MissingKey_IsNotSatisfied) {
    htn::WorldState state(1);
    htn::ErrorInfo error;
    bool satisfied = true;
    const htn::Condition condition{0, htn::ConditionOp::Equal, Value::from_bool(false)};
    HTN_CHECK(htn::evaluate(condition, state, satisfied, error) == htn::Status::Ok && !satisfied);
}

HTN_TEST(Condition_OrderingOnBool_IsTypeError) {
    htn::WorldState state(1);
    state.set(0, Value::from_bool(true));
    htn::ErrorInfo error;
    bool satisfied = false;
    const htn::Condition condition{0, htn::ConditionOp::Greater, Value::from_int(0)};
    HTN_CHECK(htn::evaluate(condition, state, satisfied, error) == htn::Status::Type);
}

HTN_TEST(Effect_AddOnMissingKeyWithoutDefault_IsMissingKey) {
    htn::WorldState state(1);
    htn::ErrorInfo error;
    const htn::Effect effect{0, htn::EffectOp::Add, Value::from_int(1), false, Value()};
    HTN_CHECK(htn::apply(effect, state, error) == htn::Status::MissingKey);
}

HTN_TEST(Effect_AddOnMissingKeyWithDefault_StartsFromDefault) {
    htn::WorldState state(1);
    htn::ErrorInfo error;
    const htn::Effect effect{0, htn::EffectOp::Add, Value::from_int(1), true, Value::from_int(10)};
    htn::apply(effect, state, error);
    HTN_CHECK(state.find(0)->as_int() == 11);
}

HTN_TEST(Effect_IntAddOverflow_IsOverflow) {
    htn::WorldState state(1);
    state.set(0, Value::from_int(INT64_MAX));
    htn::ErrorInfo error;
    const htn::Effect effect{0, htn::EffectOp::Add, Value::from_int(1), false, Value()};
    HTN_CHECK(htn::apply(effect, state, error) == htn::Status::Overflow);
}

HTN_TEST(Effect_IntMinusFloat_IsFloat) {
    htn::WorldState state(1);
    state.set(0, Value::from_int(3));
    htn::ErrorInfo error;
    const htn::Effect effect{0, htn::EffectOp::Subtract, Value::from_float(0.5), false, Value()};
    htn::apply(effect, state, error);
    HTN_CHECK(state.find(0)->kind() == htn::ValueKind::Float && state.find(0)->as_float() == 2.5);
}
