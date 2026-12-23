// C# DepthFirstStrategyTests (#15), and the argument checks every strategy shares.
#include <vector>

#include "allocation_counter.hpp"
#include "htn/strategies.hpp"
#include "strategy_support.hpp"
#include "test_framework.hpp"

using htn::DepthFirstStrategy;
using htn::Status;
using htn_test::StrategyDomain;

HTN_TEST(OrderMethods_ThreeMethods_KeepsPortOrder) {
    auto d = StrategyDomain::pick(3);
    DepthFirstStrategy strategy;

    HTN_CHECK(htn_test::order(strategy, d).ids == htn_test::ids("pick.m", {0, 1, 2}));
}

HTN_TEST(OrderMethods_EmptyList_ReturnsEmpty) {
    auto d = StrategyDomain::pick(0);
    DepthFirstStrategy strategy;
    const auto result = htn_test::order(strategy, d);

    HTN_CHECK(result.status == Status::Ok && result.ids.empty());
}

HTN_TEST(OrderMethods_SubsetOfMethods_KeepsTheGivenOrder) {
    auto d = StrategyDomain::pick(3);
    DepthFirstStrategy strategy;
    const auto methods = d.methods();

    HTN_CHECK(htn_test::order(strategy, d, {methods[2], methods[0]}).ids == htn_test::ids("pick.m", {2, 0}));
}

HTN_TEST(OrderMethods_WarmedUp_DoesNotAllocate) {
    auto d = StrategyDomain::pick(5);
    DepthFirstStrategy strategy;
    const std::vector<int32_t> methods = d.methods();
    std::vector<int32_t> out(methods.size());
    htn::ErrorInfo error;
    const int64_t before = htn_test::allocation_count();
    strategy.order_methods(*d.domain, d.compound, methods, 0, *d.state, nullptr, out, error);

    HTN_CHECK(htn_test::allocation_count() == before);
}

HTN_TEST(OrderMethods_OutputOfAnotherSize_ReturnsArgument) {
    auto d = StrategyDomain::pick(3);
    DepthFirstStrategy strategy;
    const std::vector<int32_t> methods = d.methods();
    std::vector<int32_t> out(2);
    htn::ErrorInfo error;

    HTN_CHECK(strategy.order_methods(*d.domain, d.compound, methods, 0, *d.state, nullptr, out, error)
              == Status::Argument);
}

HTN_TEST(OrderMethods_MethodOutsideTheDomain_ReturnsArgument) {
    auto d = StrategyDomain::pick(3);
    DepthFirstStrategy strategy;

    HTN_CHECK(htn_test::order(strategy, d, {0, 7}).status == Status::Argument);
}

HTN_TEST(OrderMethods_CompoundOutsideTheDomain_ReturnsArgument) {
    auto d = StrategyDomain::pick(3);
    DepthFirstStrategy strategy;
    const std::vector<int32_t> methods = d.methods();
    std::vector<int32_t> out(methods.size());
    htn::ErrorInfo error;

    HTN_CHECK(strategy.order_methods(*d.domain, 5, methods, 0, *d.state, nullptr, out, error) == Status::Argument);
}

HTN_TEST(OrderMethods_StateOfAnotherDomain_ReturnsArgument) {
    auto d = StrategyDomain::pick(3);
    auto other = StrategyDomain::pick(3);
    DepthFirstStrategy strategy;
    const std::vector<int32_t> methods = d.methods();
    std::vector<int32_t> out(methods.size());
    htn::ErrorInfo error;

    HTN_CHECK(strategy.order_methods(*d.domain, d.compound, methods, 0, *other.state, nullptr, out, error)
              == Status::Argument);
}
