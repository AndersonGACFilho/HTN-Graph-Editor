// C# DeclaredHeuristicStrategyTests (#17), and the Unreal-specific cases of #64. A C# dictionary is a
// strategy filled with add(); a C# delegate is score logic.
#include <cmath>
#include <limits>
#include <memory>
#include <string>
#include <vector>

#include "allocation_counter.hpp"
#include "htn/strategies.hpp"
#include "strategy_support.hpp"
#include "test_framework.hpp"

using htn::DeclaredHeuristicStrategy;
using htn::MethodScore;
using htn::Status;
using htn_test::RecordingScore;
using htn_test::StrategyDomain;

namespace {

std::vector<std::string> order_of(DeclaredHeuristicStrategy& strategy, int32_t method_count) {
    auto d = StrategyDomain::pick(method_count);
    return htn_test::order(strategy, d).ids;
}

}  // namespace

HTN_TEST(OrderMethods_LowerScore_ComesFirst) {
    auto strategy = htn_test::constant_scores({{"pick.m0", 2.0}, {"pick.m1", 1.0}});

    HTN_CHECK(order_of(*strategy, 2) == htn_test::ids("pick.m", {1, 0}));
}

HTN_TEST(OrderMethods_EqualScores_KeepDeclarationOrder) {
    auto strategy = htn_test::constant_scores({{"pick.m0", 1.0}, {"pick.m1", 1.0}});

    HTN_CHECK(order_of(*strategy, 2) == htn_test::ids("pick.m", {0, 1}));
}

HTN_TEST(OrderMethods_UndeclaredMethod_ScoresZero) {
    auto strategy = htn_test::constant_scores({{"pick.m0", 1.0}});

    HTN_CHECK(order_of(*strategy, 2) == htn_test::ids("pick.m", {1, 0}));
}

HTN_TEST(OrderMethods_UndeclaredAndZeroScore_KeepDeclarationOrder) {
    auto strategy = htn_test::constant_scores({{"pick.m1", 0.0}});

    HTN_CHECK(order_of(*strategy, 2) == htn_test::ids("pick.m", {0, 1}));
}

HTN_TEST(OrderMethods_CaseNineExample_ReturnsWaterBerriesStoneWood) {
    auto d = StrategyDomain::named("gather", {"water", "berries", "wood", "stone"}, {"forest_distance"});
    d.set("forest_distance", htn::Value::from_int(2));
    DeclaredHeuristicStrategy strategy;
    htn::ErrorInfo error;
    strategy.add("gather.berries", MethodScore::constant(1), error);
    strategy.add("gather.wood", htn_test::key_score("forest_distance"), error);
    strategy.add("gather.stone", MethodScore::constant(1), error);

    HTN_CHECK(htn_test::order(strategy, d).ids
              == (std::vector<std::string>{"gather.water", "gather.berries", "gather.stone", "gather.wood"}));
}

HTN_TEST(OrderMethods_StateDependentScore_ReadsSimulatedState) {
    auto d = StrategyDomain::pick(2, {"cost"});
    d.set("cost", htn::Value::from_int(9));
    DeclaredHeuristicStrategy strategy;
    htn::ErrorInfo error;
    strategy.add("pick.m0", htn_test::key_score("cost"), error);
    strategy.add("pick.m1", MethodScore::constant(5), error);

    HTN_CHECK(htn_test::order(strategy, d).ids == htn_test::ids("pick.m", {1, 0}));
}

HTN_TEST(OrderMethods_NegativeInfinity_ComesFirst) {
    auto strategy = htn_test::constant_scores(
        {{"pick.m0", std::numeric_limits<double>::infinity()}, {"pick.m1", -std::numeric_limits<double>::infinity()}});

    HTN_CHECK(order_of(*strategy, 3) == htn_test::ids("pick.m", {1, 2, 0}));
}

HTN_TEST(OrderMethods_EachScore_EvaluatedOnce) {
    int calls = 0;
    DeclaredHeuristicStrategy strategy;
    htn::ErrorInfo error;
    strategy.add("pick.m0", MethodScore::from_logic(std::make_shared<RecordingScore>(1.0, &calls)), error);
    strategy.add("pick.m1", MethodScore::from_logic(std::make_shared<RecordingScore>(0.0, &calls)), error);
    order_of(strategy, 2);

    HTN_CHECK(calls == 2);
}

HTN_TEST(OrderMethods_Scores_EvaluatedInDeclarationOrder) {
    std::vector<std::string> seen;
    DeclaredHeuristicStrategy strategy;
    htn::ErrorInfo error;
    strategy.add("pick.m1", MethodScore::from_logic(std::make_shared<RecordingScore>(0.0, nullptr, &seen, "m1")),
                 error);
    strategy.add("pick.m0", MethodScore::from_logic(std::make_shared<RecordingScore>(1.0, nullptr, &seen, "m0")),
                 error);
    order_of(strategy, 2);

    HTN_CHECK(seen == (std::vector<std::string>{"m0", "m1"}));
}

HTN_TEST(OrderMethods_NaNScore_ThrowsInvalidOperationException) {
    auto d = StrategyDomain::pick(1);
    auto strategy = htn_test::constant_scores({{"pick.m0", std::nan("")}});
    const auto result = htn_test::order(*strategy, d);

    HTN_CHECK(result.status == Status::InvalidOperation && result.error.message == "Score of method 'pick.m0' is NaN.");
}

HTN_TEST(OrderMethods_EmptyList_ReturnsEmpty) {
    auto d = StrategyDomain::pick(0);
    DeclaredHeuristicStrategy strategy;
    const auto result = htn_test::order(strategy, d);

    HTN_CHECK(result.status == Status::Ok && result.ids.empty());
}

HTN_TEST(Constructor_CallerMutatesDictionary_OrderUnchanged) {
    std::string id = "pick.m0";
    DeclaredHeuristicStrategy strategy;
    htn::ErrorInfo error;
    strategy.add(id, MethodScore::constant(2), error);
    id = "pick.m1";

    HTN_CHECK(order_of(strategy, 2) == htn_test::ids("pick.m", {1, 0}));
}

HTN_TEST(Constructor_NullScoreValue_ThrowsArgumentNullException) {
    DeclaredHeuristicStrategy strategy;
    htn::ErrorInfo error;
    const Status status = strategy.add("pick.m0", MethodScore::from_logic(nullptr), error);

    HTN_CHECK(status == Status::Argument && error.argument == htn::ArgumentKind::Scores
              && error.message == "Score of method 'pick.m0' is null.");
}

HTN_TEST(Add_RepeatedMethodId_ReturnsArgument) {
    DeclaredHeuristicStrategy strategy;
    htn::ErrorInfo error;
    strategy.add("pick.m0", MethodScore::constant(1), error);
    const Status status = strategy.add("pick.m0", MethodScore::constant(2), error);

    HTN_CHECK(status == Status::Argument && error.message == "Method 'pick.m0' already has a score");
}

HTN_TEST(ScoredMethodIds_AfterAdds_ListsThemInDeclarationOrder) {
    auto strategy = htn_test::constant_scores({{"pick.m1", 1.0}, {"pick.m0", 2.0}});
    const auto ids = strategy->scored_method_ids();

    HTN_CHECK(std::vector<std::string>(ids.begin(), ids.end()) == htn_test::ids("pick.m", {1, 0}));
}

HTN_TEST(FindUnknownMethodIds_IdNotInDomain_ReturnsIt) {
    auto d = StrategyDomain::pick(2);
    auto strategy = htn_test::constant_scores({{"pick.m0", 1.0}, {"pick.zz", 1.0}});
    std::vector<std::string> unknown;
    strategy->find_unknown_method_ids(*d.domain, unknown);

    HTN_CHECK(unknown == (std::vector<std::string>{"pick.zz"}));
}

HTN_TEST(FindUnknownMethodIds_AllIdsKnown_ReturnsEmpty) {
    auto d = StrategyDomain::pick(2);
    auto strategy = htn_test::constant_scores({{"pick.m0", 1.0}, {"pick.m1", 1.0}});
    std::vector<std::string> unknown{"stale"};
    strategy->find_unknown_method_ids(*d.domain, unknown);

    HTN_CHECK(unknown.empty());
}

HTN_TEST(FindUnknownMethodIds_SeveralUnknown_SortsOrdinally) {
    auto d = StrategyDomain::pick(1);
    auto strategy = htn_test::constant_scores({{"pick.zz", 1.0}, {"pick.Zz", 1.0}, {"pick.a", 1.0}});
    std::vector<std::string> unknown;
    strategy->find_unknown_method_ids(*d.domain, unknown);

    HTN_CHECK(unknown == (std::vector<std::string>{"pick.Zz", "pick.a", "pick.zz"}));
}

HTN_TEST(GetLastScores_AfterCall_FollowsReturnedOrder) {
    auto strategy = htn_test::constant_scores({{"pick.m0", 2.0}, {"pick.m1", 1.0}});
    order_of(*strategy, 3);
    const auto scores = strategy->last_scores();

    HTN_CHECK(std::vector<double>(scores.begin(), scores.end()) == (std::vector<double>{0.0, 1.0, 2.0}));
}

HTN_TEST(OrderMethods_ScoreError_ReturnsFirstError) {
    auto d = StrategyDomain::pick(3, {"cost"});
    d.set("cost", htn::Value::from_bool(true));
    int calls = 0;
    DeclaredHeuristicStrategy strategy;
    htn::ErrorInfo error;
    strategy.add("pick.m0", htn_test::key_score("missing"), error);
    strategy.add("pick.m1", htn_test::key_score("cost"), error);
    strategy.add("pick.m2", MethodScore::from_logic(std::make_shared<RecordingScore>(1.0, &calls)), error);
    const auto result = htn_test::order(strategy, d);

    HTN_CHECK(result.status == Status::MissingKey && result.error.element == d.methods()[0]
              && result.error.element_kind == htn::ElementKind::Method && calls == 0
              && result.error.message == "Score key 'missing' is missing from the world state.");
}

HTN_TEST(OrderMethods_FailedCall_ClearsTheLastScores) {
    auto d = StrategyDomain::pick(2);
    auto strategy = htn_test::constant_scores({{"pick.m1", std::nan("")}});
    htn_test::order(*strategy, d, {d.methods()[0]});
    htn_test::order(*strategy, d);

    HTN_CHECK(strategy->last_scores().empty());
}

HTN_TEST(OrderMethods_LogicScoreFailing_ReturnsCallbackWithTheMethodAndCode) {
    auto d = StrategyDomain::pick(2);
    DeclaredHeuristicStrategy strategy;
    htn::ErrorInfo error;
    strategy.add("pick.m1", MethodScore::from_logic(std::make_shared<RecordingScore>(1.0, nullptr, nullptr, "", -3)),
                 error);
    const auto result = htn_test::order(strategy, d);

    HTN_CHECK(result.status == Status::Callback && result.error.a == -3 && result.error.element == d.methods()[1]);
}

HTN_TEST(OrderMethods_WarmedUp_DoesNotAllocate) {
    auto d = StrategyDomain::pick(5, {"cost"});
    d.set("cost", htn::Value::from_float(1.5));
    DeclaredHeuristicStrategy strategy;
    htn::ErrorInfo error;
    strategy.add("pick.m0", htn_test::key_score("cost"), error);
    strategy.add("pick.m3", MethodScore::constant(-1), error);
    strategy.add("pick.m4", MethodScore::from_logic(std::make_shared<RecordingScore>(0.5)), error);
    const std::vector<int32_t> methods = d.methods();
    std::vector<int32_t> out(methods.size());
    strategy.order_methods(*d.domain, d.compound, methods, 0, *d.state, nullptr, out, error);
    const int64_t before = htn_test::allocation_count();
    strategy.order_methods(*d.domain, d.compound, methods, 0, *d.state, nullptr, out, error);

    HTN_CHECK(htn_test::allocation_count() == before);
}
