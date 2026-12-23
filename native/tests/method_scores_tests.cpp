// C# MethodScoresTests (#17): constant and key scores.
#include "htn/strategies.hpp"
#include "strategy_support.hpp"
#include "test_framework.hpp"

using htn::MethodScore;
using htn::Status;
using htn_test::StrategyDomain;

HTN_TEST(Constant_AnyState_ReturnsValue) {
    auto d = StrategyDomain::pick(0);

    HTN_CHECK(htn_test::evaluate(MethodScore::constant(3.5), *d.state).value == 3.5);
}

HTN_TEST(FromKey_IntValue_ReturnsDouble) {
    auto d = StrategyDomain::pick(0, {"cost"});
    d.set("cost", htn::Value::from_int(2));

    HTN_CHECK(htn_test::evaluate(htn_test::key_score("cost"), *d.state).value == 2.0);
}

HTN_TEST(FromKey_FloatValue_ReturnsValue) {
    auto d = StrategyDomain::pick(0, {"cost"});
    d.set("cost", htn::Value::from_float(1.5));

    HTN_CHECK(htn_test::evaluate(htn_test::key_score("cost"), *d.state).value == 1.5);
}

HTN_TEST(FromKey_MissingKey_ThrowsKeyNotFoundException) {
    auto d = StrategyDomain::pick(0, {"cost"});
    const auto scored = htn_test::evaluate(htn_test::key_score("cost"), *d.state);

    HTN_CHECK(scored.status == Status::MissingKey && scored.error.key == 0
              && scored.error.message == "Score key 'cost' is missing from the world state.");
}

HTN_TEST(FromKey_KeyTheDomainDoesNotKnow_ThrowsKeyNotFoundException) {
    auto d = StrategyDomain::pick(0);
    const auto scored = htn_test::evaluate(htn_test::key_score("cost"), *d.state);

    HTN_CHECK(scored.status == Status::MissingKey && scored.error.key == -1);
}

HTN_TEST(FromKey_BoolValue_ThrowsWorldValueException) {
    auto d = StrategyDomain::pick(0, {"cost"});
    d.set("cost", htn::Value::from_bool(true));
    const auto scored = htn_test::evaluate(htn_test::key_score("cost"), *d.state);

    HTN_CHECK(scored.status == Status::Type
              && scored.error.message == "Score key 'cost' holds Bool; expected Int or Float.");
}

HTN_TEST(FromKey_StringValue_ThrowsWorldValueException) {
    auto d = StrategyDomain::pick(0, {"cost"});
    std::int32_t id = -1;
    d.state->intern_string("far", id);
    d.set("cost", htn::Value::from_string(id));

    HTN_CHECK(htn_test::evaluate(htn_test::key_score("cost"), *d.state).error.message
              == "Score key 'cost' holds String; expected Int or Float.");
}

HTN_TEST(FromKey_BlankKey_ThrowsArgumentException) {
    MethodScore score;
    htn::ErrorInfo error;
    const Status status = MethodScore::from_key(" \t", score, error);

    HTN_CHECK(status == Status::Argument && error.argument == htn::ArgumentKind::ScoreKey
              && error.message == "The score key must not be blank");
}
