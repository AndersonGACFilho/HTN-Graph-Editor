// C# RandomStrategyTests (#15) with a scripted generator (C# ScriptedRandom); the C# null-generator
// case has no counterpart (the generator is a reference). The Unreal-specific cases of #64 follow.
#include <map>
#include <string>
#include <vector>

#include "allocation_counter.hpp"
#include "htn/strategies.hpp"
#include "strategy_support.hpp"
#include "test_framework.hpp"

using htn::RandomStrategy;
using htn_test::ScriptedRandom;
using htn_test::StrategyDomain;

namespace {

std::vector<std::string> order_of(RandomStrategy& strategy, int32_t method_count) {
    auto d = StrategyDomain::pick(method_count);
    return htn_test::order(strategy, d).ids;
}

// The orders of `calls` calls with `method_count` methods, each joined with ",".
std::vector<std::string> orders(RandomStrategy& strategy, int32_t method_count, int32_t calls) {
    auto d = StrategyDomain::pick(method_count);
    std::vector<std::string> out;
    for (int32_t i = 0; i < calls; ++i) {
        std::string joined;
        for (const std::string& id : htn_test::order(strategy, d).ids) {
            joined += joined.empty() ? id : "," + id;
        }
        out.push_back(joined);
    }
    return out;
}

}  // namespace

HTN_TEST(OrderMethods_SameSeedSameCalls_ReturnsSameOrders) {
    RandomStrategy first(42);
    RandomStrategy second(42);

    HTN_CHECK(orders(first, 5, 20) == orders(second, 5, 20));
}

HTN_TEST(OrderMethods_DifferentSeeds_ProducesADifferentOrderWithinTwentyCalls) {
    RandomStrategy first(1);
    RandomStrategy second(2);

    HTN_CHECK(orders(first, 5, 20) != orders(second, 5, 20));
}

HTN_TEST(OrderMethods_EqualScores_KeepsDeclarationOrder) {
    ScriptedRandom random({0.5});
    RandomStrategy strategy(random);

    HTN_CHECK(order_of(strategy, 3) == htn_test::ids("pick.m", {0, 1, 2}));
}

HTN_TEST(OrderMethods_LowerScoreFirst_SortsAscending) {
    ScriptedRandom random({0.9, 0.1, 0.5});
    RandomStrategy strategy(random);

    HTN_CHECK(order_of(strategy, 3) == htn_test::ids("pick.m", {1, 2, 0}));
}

HTN_TEST(OrderMethods_ThreeMethods_DrawsThreeValues) {
    ScriptedRandom random({0.5});
    RandomStrategy strategy(random);
    order_of(strategy, 3);

    HTN_CHECK(random.calls() == 3);
}

HTN_TEST(OrderMethods_EmptyList_DrawsNothing) {
    ScriptedRandom random({0.5});
    RandomStrategy strategy(random);
    order_of(strategy, 0);

    HTN_CHECK(random.calls() == 0);
}

HTN_TEST(OrderMethods_SingleMethod_DrawsOneValue) {
    ScriptedRandom random({0.5});
    RandomStrategy strategy(random);
    order_of(strategy, 1);

    HTN_CHECK(random.calls() == 1);
}

HTN_TEST(OrderMethods_AnyInput_ReturnsPermutationOfInput) {
    auto d = StrategyDomain::pick(5);
    RandomStrategy strategy(3);
    bool all = true;
    std::vector<uint8_t> used;
    for (int32_t i = 0; i < 100; ++i) {
        const std::vector<int32_t> methods = d.methods();
        std::vector<int32_t> out(methods.size());
        htn::ErrorInfo error;
        strategy.order_methods(*d.domain, d.compound, methods, 0, *d.state, nullptr, out, error);
        all = all && htn::is_permutation_of(methods, out, used);
    }

    HTN_CHECK(all);
}

HTN_TEST(OrderMethods_ManyCalls_FirstPositionIsUniform) {
    auto d = StrategyDomain::pick(3);
    RandomStrategy strategy(7);
    std::map<std::string, int32_t> firsts;
    for (int32_t i = 0; i < 10000; ++i) {
        ++firsts[htn_test::order(strategy, d).ids[0]];
    }
    bool uniform = firsts.size() == 3;
    for (const auto& [id, count] : firsts) {
        uniform = uniform && count >= 3000 && count <= 3700;
    }

    HTN_CHECK(uniform);
}

HTN_TEST(GetLastDraws_AfterCall_HasOneDrawPerMethod) {
    ScriptedRandom random({0.9, 0.1, 0.5});
    RandomStrategy strategy(random);
    order_of(strategy, 3);
    const auto draws = strategy.last_draws();

    HTN_CHECK(std::vector<double>(draws.begin(), draws.end()) == (std::vector<double>{0.9, 0.1, 0.5}));
}

HTN_TEST(OrderMethods_NonEmptyOutput_IsEmptiedFirst) {
    auto d = StrategyDomain::pick(2);
    RandomStrategy strategy(1);
    const std::vector<int32_t> methods = d.methods();
    std::vector<int32_t> out{99, 99};
    htn::ErrorInfo error;
    strategy.order_methods(*d.domain, d.compound, methods, 0, *d.state, nullptr, out, error);
    std::vector<uint8_t> used;

    HTN_CHECK(htn::is_permutation_of(methods, out, used));
}

HTN_TEST(OrderMethods_Seed42_DrawsTheSystemRandomSequence) {
    RandomStrategy strategy(42);
    order_of(strategy, 3);
    const auto draws = strategy.last_draws();

    // new System.Random(42).NextDouble() x3 (dotnet 10; see system_random_tests.cpp).
    HTN_CHECK(std::vector<double>(draws.begin(), draws.end())
              == (std::vector<double>{0.6681064659115423, 0.14090729837348093, 0.12551828945312568}));
}

HTN_TEST(OrderMethods_Seed42_SortsTheDrawsAscending) {
    RandomStrategy strategy(42);

    // Draws 0.668, 0.141, 0.126: third, second, first.
    HTN_CHECK(order_of(strategy, 3) == htn_test::ids("pick.m", {2, 1, 0}));
}

HTN_TEST(OrderMethods_LargeInput_SortsStably) {
    ScriptedRandom random({0.5, 0.25, 0.5, 0.25, 0.75});
    RandomStrategy strategy(random);

    // Twenty methods: draws cycle 0.5, 0.25, 0.5, 0.25, 0.75 (merge sort beyond one run).
    const auto ordered = order_of(strategy, 20);

    HTN_CHECK(ordered
              == htn_test::ids("pick.m", {1, 3, 6, 8, 11, 13, 16, 18, 0, 2, 5, 7, 10, 12, 15, 17, 4, 9, 14, 19}));
}

HTN_TEST(OrderMethods_WarmedUp_DoesNotAllocate) {
    auto d = StrategyDomain::pick(5);
    RandomStrategy strategy(5);
    const std::vector<int32_t> methods = d.methods();
    std::vector<int32_t> out(methods.size());
    htn::ErrorInfo error;
    strategy.order_methods(*d.domain, d.compound, methods, 0, *d.state, nullptr, out, error);
    const int64_t before = htn_test::allocation_count();
    strategy.order_methods(*d.domain, d.compound, methods, 0, *d.state, nullptr, out, error);

    HTN_CHECK(htn_test::allocation_count() == before);
}

HTN_TEST(OrderMethods_Seed42FiveMethods_ReturnsTheCSharpOrders) {
    // The C# RandomStrategy(42) on the same five methods, three calls (printed on .NET 10).
    RandomStrategy strategy(42);

    HTN_CHECK(orders(strategy, 5, 3)
              == (std::vector<std::string>{"pick.m2,pick.m1,pick.m4,pick.m3,pick.m0",
                                           "pick.m3,pick.m0,pick.m2,pick.m1,pick.m4",
                                           "pick.m0,pick.m1,pick.m3,pick.m4,pick.m2"}));
}

HTN_TEST(OrderMethods_Seed7FiveMethods_ReturnsTheCSharpOrders) {
    RandomStrategy strategy(7);

    HTN_CHECK(orders(strategy, 5, 3)
              == (std::vector<std::string>{"pick.m3,pick.m4,pick.m0,pick.m2,pick.m1",
                                           "pick.m1,pick.m0,pick.m3,pick.m4,pick.m2",
                                           "pick.m3,pick.m2,pick.m0,pick.m4,pick.m1"}));
}
