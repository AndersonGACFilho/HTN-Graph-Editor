// Strategies written in an engine's language (ADR 0002, decision 3): the core verifies their orders
// with the C# planner's permutation check and message (C# PlannerTests' strategy cases, #16).
#include <algorithm>
#include <functional>
#include <span>
#include <string>
#include <vector>

#include "allocation_counter.hpp"
#include "htn/strategies.hpp"
#include "strategy_support.hpp"
#include "test_framework.hpp"

using htn::Status;
using htn_test::StrategyDomain;

namespace {

using OrderFunction = std::function<int32_t(std::span<const int32_t>, std::span<int32_t>, void*)>;

// A callback strategy that runs a C++ function.
class FunctionStrategy final : public htn::CallbackStrategy {
public:
    FunctionStrategy(std::string_view name, OrderFunction function)
        : htn::CallbackStrategy(name), function_(std::move(function)) {}

    int32_t calls = 0;
    int32_t last_depth = -1;

private:
    int32_t order_external(const htn::Domain&, int32_t, std::span<const int32_t> feasible, int32_t depth,
                           const htn::WorldState&, void* context, std::span<int32_t> out) override {
        ++calls;
        last_depth = depth;
        return function_(feasible, out, context);
    }

    OrderFunction function_;
};

int32_t reverse(std::span<const int32_t> feasible, std::span<int32_t> out, void*) {
    std::reverse_copy(feasible.begin(), feasible.end(), out.begin());
    return static_cast<int32_t>(feasible.size());
}

}  // namespace

HTN_TEST(OrderMethods_ReverseStrategy_ReturnsItsOrder) {
    auto d = StrategyDomain::pick(3);
    FunctionStrategy strategy("ReverseStrategy", reverse);

    HTN_CHECK(htn_test::order(strategy, d).ids == htn_test::ids("pick.m", {2, 1, 0}));
}

HTN_TEST(OrderMethods_EmptyList_CallsTheStrategyOnce) {
    auto d = StrategyDomain::pick(0);
    FunctionStrategy strategy("ReverseStrategy", reverse);
    htn_test::order(strategy, d);

    HTN_CHECK(strategy.calls == 1);
}

HTN_TEST(OrderMethods_Depth_ReachesTheStrategy) {
    auto d = StrategyDomain::pick(2);
    FunctionStrategy strategy("ReverseStrategy", reverse);
    htn_test::order(strategy, d, d.methods(), 4);

    HTN_CHECK(strategy.last_depth == 4);
}

HTN_TEST(OrderMethods_Context_ReachesTheStrategy) {
    auto d = StrategyDomain::pick(1);
    void* seen = nullptr;
    int marker = 0;
    FunctionStrategy strategy("Recording",
                              [&seen](std::span<const int32_t> feasible, std::span<int32_t> out, void* context) {
                                  seen = context;
                                  std::copy(feasible.begin(), feasible.end(), out.begin());
                                  return static_cast<int32_t>(feasible.size());
                              });
    htn_test::order(strategy, d, d.methods(), 0, &marker);

    HTN_CHECK(seen == &marker);
}

HTN_TEST(Plan_StrategyDropsMethod_ThrowsMethodOrderingException) {
    auto d = StrategyDomain::pick(3);
    FunctionStrategy strategy("DropFirstStrategy",
                              [](std::span<const int32_t> feasible, std::span<int32_t> out, void*) {
                                  std::copy(feasible.begin() + 1, feasible.end(), out.begin());
                                  return static_cast<int32_t>(feasible.size()) - 1;
                              });
    const auto result = htn_test::order(strategy, d);

    HTN_CHECK(result.status == Status::MethodOrdering
              && result.error.message
                     == "Strategy DropFirstStrategy returned an invalid order for task 'pick': expected a permutation of "
                        "[pick.m0, pick.m1, pick.m2], got [pick.m1, pick.m2].");
}

HTN_TEST(Plan_StrategyDuplicatesMethod_ThrowsMethodOrderingException) {
    auto d = StrategyDomain::pick(3);
    FunctionStrategy strategy("DuplicateFirstStrategy",
                              [](std::span<const int32_t> feasible, std::span<int32_t> out, void*) {
                                  std::copy(feasible.begin(), feasible.end(), out.begin());
                                  out[1] = out[0];
                                  return static_cast<int32_t>(feasible.size());
                              });
    const auto result = htn_test::order(strategy, d);

    HTN_CHECK(result.status == Status::MethodOrdering && result.error.element == d.compound
              && result.error.element_kind == htn::ElementKind::Compound
              && result.error.message
                     == "Strategy DuplicateFirstStrategy returned an invalid order for task 'pick': expected a "
                        "permutation of [pick.m0, pick.m1, pick.m2], got [pick.m0, pick.m0, pick.m2].");
}

HTN_TEST(OrderMethods_LongerOrder_ReturnsMethodOrdering) {
    auto d = StrategyDomain::pick(2);
    FunctionStrategy strategy("Longer", [](std::span<const int32_t> feasible, std::span<int32_t> out, void*) {
        std::copy(feasible.begin(), feasible.end(), out.begin());
        return static_cast<int32_t>(feasible.size()) + 1;
    });

    HTN_CHECK(htn_test::order(strategy, d).error.message
              == "Strategy Longer returned an invalid order for task 'pick': expected a permutation of [pick.m0, "
                 "pick.m1], got [pick.m0, pick.m1, ...].");
}

HTN_TEST(OrderMethods_UnknownMethodIndex_ReadsNullInTheMessage) {
    auto d = StrategyDomain::pick(2);
    FunctionStrategy strategy("Unknown", [](std::span<const int32_t> feasible, std::span<int32_t> out, void*) {
        out[0] = feasible[0];
        out[1] = 99;
        return 2;
    });

    HTN_CHECK(htn_test::order(strategy, d).error.message
              == "Strategy Unknown returned an invalid order for task 'pick': expected a permutation of [pick.m0, "
                 "pick.m1], got [pick.m0, null].");
}

HTN_TEST(OrderMethods_NegativeCode_ReturnsCallbackWithTheCompoundAndCode) {
    auto d = StrategyDomain::pick(2);
    FunctionStrategy strategy("Failing", [](std::span<const int32_t>, std::span<int32_t>, void*) { return -7; });
    const auto result = htn_test::order(strategy, d);

    HTN_CHECK(result.status == Status::Callback && result.error.a == -7 && result.error.element == d.compound
              && result.error.element_kind == htn::ElementKind::Compound);
}

HTN_TEST(OrderMethods_FromInsideItsOwnCall_IsReentrant) {
    auto d = StrategyDomain::pick(2);
    Status inner = Status::Ok;
    std::string message;
    FunctionStrategy* self = nullptr;
    FunctionStrategy strategy("Nested", [&](std::span<const int32_t> feasible, std::span<int32_t> out, void*) {
        std::vector<int32_t> nested(feasible.size());
        htn::ErrorInfo error;
        inner = self->order_methods(*d.domain, d.compound, feasible, 0, *d.state, nullptr, nested, error);
        message = error.message;
        std::copy(feasible.begin(), feasible.end(), out.begin());
        return static_cast<int32_t>(feasible.size());
    });
    self = &strategy;
    htn_test::order(strategy, d);

    HTN_CHECK(inner == Status::Reentrant && message == "Strategy 'Nested' is not reentrant.");
}

HTN_TEST(IsPermutationOf_RepeatedInputEntry_NeedsItTwice) {
    std::vector<uint8_t> used;
    const std::vector<int32_t> feasible{1, 1, 2};

    HTN_CHECK(htn::is_permutation_of(feasible, std::vector<int32_t>{2, 1, 1}, used)
              && !htn::is_permutation_of(feasible, std::vector<int32_t>{2, 2, 1}, used));
}

HTN_TEST(OrderMethods_WarmedUpCallbackStrategy_DoesNotAllocate) {
    auto d = StrategyDomain::pick(5);
    FunctionStrategy strategy("ReverseStrategy", reverse);
    const std::vector<int32_t> methods = d.methods();
    std::vector<int32_t> out(methods.size());
    htn::ErrorInfo error;
    strategy.order_methods(*d.domain, d.compound, methods, 0, *d.state, nullptr, out, error);
    const int64_t before = htn_test::allocation_count();
    strategy.order_methods(*d.domain, d.compound, methods, 0, *d.state, nullptr, out, error);

    HTN_CHECK(htn_test::allocation_count() == before);
}
