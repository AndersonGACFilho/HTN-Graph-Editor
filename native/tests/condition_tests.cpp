// Port of HtnGraph.Tests.Conditions.ConditionTests (#9). Keys are interned key ids. Not ported:
// Constructor_NullKey (C#-only API); the native core reports a key its symbols do not know instead.
#include <string>

#include "htn/conditions.hpp"
#include "htn/world_state.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::ConditionOp;
using htn::Status;
using htn::WorldState;
using htn_test::b;
using htn_test::f;
using htn_test::i;

namespace {

// Keys Ammo (0), HasA (1), Flag (2), Name (3), Speed (4), a (5); literals "Bob" (0), "x" (1).
const htn::Symbols& symbols() {
    static const htn::Symbols value =
        htn_test::symbols_with({"Ammo", "HasA", "Flag", "Name", "Speed", "a"}, {"Bob", "x"});
    return value;
}

constexpr htn::KeyId kAmmo = 0;
constexpr htn::KeyId kHasA = 1;
constexpr htn::KeyId kFlag = 2;
constexpr htn::KeyId kName = 3;
constexpr htn::KeyId kSpeed = 4;
constexpr htn::KeyId kA = 5;

struct Made {
    Status status = Status::Ok;
    htn::Condition condition;
    htn::ErrorInfo error;
};

Made make(htn::KeyId key, int32_t op, const htn::Value& expected) {
    Made made;
    made.status = htn::make_condition(symbols(), key, op, expected, made.condition, made.error);
    return made;
}

struct Evaluated {
    Status status = Status::Ok;
    bool satisfied = false;
    htn::ErrorInfo error;
};

Evaluated evaluate(const htn::Condition& condition, const WorldState& state) {
    Evaluated evaluated;
    evaluated.status = htn::evaluate(condition, state, evaluated.satisfied, evaluated.error);
    return evaluated;
}

std::string text(const htn::Condition& condition) {
    std::string out;
    htn::append_text(out, condition, symbols());
    return out;
}

htn::Condition flag_greater_than_zero() { return htn_test::condition(symbols(), kFlag, ConditionOp::Greater, i(0)); }

}  // namespace

HTN_TEST(IsSatisfied_MissingKey_ReturnsFalse) {
    const WorldState state(symbols());
    const Evaluated e = evaluate(htn_test::condition(symbols(), kAmmo, ConditionOp::Greater, i(0)), state);
    HTN_CHECK(e.status == Status::Ok && !e.satisfied);
}

HTN_TEST(IsSatisfied_EqualValue_ReturnsTrue) {
    WorldState state(symbols());
    state.set(kHasA, b(true));
    HTN_CHECK(evaluate(htn_test::condition(symbols(), kHasA, ConditionOp::Equal, b(true)), state).satisfied);
}

HTN_TEST(IsSatisfied_BoolKeyComparedWithOne_ReturnsFalse) {
    WorldState state(symbols());
    state.set(kFlag, b(true));
    const Evaluated e = evaluate(htn_test::condition(symbols(), kFlag, ConditionOp::Equal, i(1)), state);
    HTN_CHECK(e.status == Status::Ok && !e.satisfied);
}

HTN_TEST(IsSatisfied_GreaterOnBoolKey_ThrowsWorldValueException) {
    WorldState state(symbols());
    state.set(kFlag, b(true));
    HTN_CHECK(evaluate(flag_greater_than_zero(), state).status == Status::Type);
}

HTN_TEST(IsSatisfied_GreaterOnBoolKey_MessageNamesCondition) {
    WorldState state(symbols());
    state.set(kFlag, b(true));
    HTN_CHECK(evaluate(flag_greater_than_zero(), state).error.message
              == "Condition 'Flag > 0': Operator '>' requires numeric values. Got Bool and Int.");
}

HTN_TEST(Constructor_UndefinedOperator_ThrowsArgumentOutOfRangeException) {
    const Made made = make(kA, 99, i(1));
    HTN_CHECK(made.status == Status::Argument && made.error.argument == htn::ArgumentKind::Operator
              && made.error.op == 99 && made.error.message == "Invalid condition operator");
}

HTN_TEST(Constructor_GreaterWithStringExpected_ThrowsWorldValueException) {
    HTN_CHECK(make(kA, static_cast<int32_t>(ConditionOp::Greater), htn::Value::from_string(1)).status == Status::Type);
}

HTN_TEST(Constructor_EqualWithStringExpected_IsAllowed) {
    HTN_CHECK(make(kName, static_cast<int32_t>(ConditionOp::Equal), htn::Value::from_string(0)).status == Status::Ok);
}

HTN_TEST(Equals_SameKeyOperatorValue_IsTrue) {
    HTN_CHECK(htn::equals(htn_test::condition(symbols(), kA, ConditionOp::Less, i(3)),
                          htn_test::condition(symbols(), kA, ConditionOp::Less, i(3))));
}

HTN_TEST(Equals_IntAndFloatExpected_IsFalse) {
    HTN_CHECK(!htn::equals(htn_test::condition(symbols(), kA, ConditionOp::Equal, i(1)),
                           htn_test::condition(symbols(), kA, ConditionOp::Equal, f(1.0))));
}

HTN_TEST(ToString_StringExpected_QuotesValue) {
    HTN_CHECK(text(htn_test::condition(symbols(), kName, ConditionOp::Equal, htn::Value::from_string(0)))
              == "Name = \"Bob\"");
}

HTN_TEST(ToString_LessOrEqual_UsesSpecSymbol) {
    HTN_CHECK(text(htn_test::condition(symbols(), kSpeed, ConditionOp::LessOrEqual, f(2.5))) == "Speed <= 2.5");
}

HTN_TEST(Constructor_GreaterWithStringExpected_UsesTheCSharpMessage) {
    HTN_CHECK(make(kA, static_cast<int32_t>(ConditionOp::Greater), htn::Value::from_string(1)).error.message
              == "Operator '>' requires a numeric expected value for key 'a'. Got String.");
}

HTN_TEST(Constructor_KeyOutsideTheSymbols_IsArgument) {
    const Made made = make(17, static_cast<int32_t>(ConditionOp::Equal), i(1));
    HTN_CHECK(made.status == Status::Argument && made.error.argument == htn::ArgumentKind::Key);
}

HTN_TEST(Constructor_StringThatIsNoLiteral_IsArgument) {
    const Made made = make(kName, static_cast<int32_t>(ConditionOp::Equal), htn::Value::from_string(9));
    HTN_CHECK(made.status == Status::Argument && made.error.argument == htn::ArgumentKind::Value);
}

HTN_TEST(IsSatisfied_StringConditionOnRuntimeText_ComparesByText) {
    WorldState state(symbols());
    state.set_string(kName, "Bob");
    HTN_CHECK(evaluate(htn_test::condition(symbols(), kName, ConditionOp::Equal, htn::Value::from_string(0)), state)
                  .satisfied);
}
