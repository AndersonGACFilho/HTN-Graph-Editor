// The strategies of ABI 5 through the C ABI: built-in strategies, scores, diagnostics, the callback
// strategy and its permutation check, and the last error of a strategy handle.
#include <cstring>
#include <string>
#include <vector>

#include "htn/htn.h"
#include "test_framework.hpp"

namespace {

// Compound "pick" with methods pick.m0 ... pick.m(count-1), each calling primitive step<i>, the key
// "cost", and a state of the domain.
struct PickDomain {
    htn_domain* domain = nullptr;
    htn_state* state = nullptr;
    int32_t cost = -1;
    int32_t compound = -1;
    std::vector<int32_t> methods;

    explicit PickDomain(int32_t count) {
        htn_builder* builder = htn_builder_create("Test", "test");
        htn_builder_intern_key(builder, "cost", &cost);
        htn_builder_compound(builder, "Pick", "pick", &compound);
        for (int32_t i = 0; i < count; ++i) {
            const std::string index = std::to_string(i);
            int32_t method = -1;
            int32_t primitive = -1;
            htn_builder_method(builder, compound, ("M" + index).c_str(), ("pick.m" + index).c_str(), &method);
            htn_builder_action(builder, method, ("Step " + index).c_str(), ("step" + index).c_str(), &primitive);
        }
        htn_builder_build(builder, &domain);
        htn_builder_destroy(builder);
        state = htn_state_create(domain);
        htn_domain_find_compound(domain, "pick", &compound);
        for (int32_t i = 0; i < count; ++i) {
            int32_t method = -1;
            htn_compound_method(domain, compound, i, &method);
            methods.push_back(method);
        }
    }

    PickDomain(const PickDomain&) = delete;
    PickDomain& operator=(const PickDomain&) = delete;

    ~PickDomain() {
        htn_state_destroy(state);
        htn_domain_destroy(domain);
    }

    std::string id(int32_t method) const {
        char buffer[64];
        int32_t length = 0;
        return htn_method_id_utf8(domain, method, buffer, 64, &length) == HTN_OK
                   ? std::string(buffer, static_cast<std::size_t>(length))
                   : "null";
    }

    // Orders every method: the IDs in order, or "error <status>".
    std::vector<std::string> order(htn_strategy* strategy, void* context = nullptr) const {
        std::vector<int32_t> out(methods.size(), -1);
        const int32_t status = htn_strategy_order(strategy, domain, state, compound, methods.data(),
                                                  static_cast<int32_t>(methods.size()), 0, context, out.data());
        if (status != HTN_OK) {
            return {"error " + std::to_string(status)};
        }
        std::vector<std::string> ids;
        for (const int32_t method : out) {
            ids.push_back(id(method));
        }
        return ids;
    }
};

std::string last_message(const htn_strategy* strategy) {
    char buffer[512];
    int32_t length = 0;
    return htn_strategy_last_error_message(strategy, buffer, 512, &length) == HTN_OK
               ? std::string(buffer, static_cast<std::size_t>(length))
               : "<error>";
}

int32_t reverse_order(const htn_domain*, const htn_state*, int32_t, const int32_t* feasible, int32_t count, int32_t,
                      int32_t* out_order, void* user, void*) {
    ++*static_cast<int*>(user);
    for (int32_t i = 0; i < count; ++i) {
        out_order[i] = feasible[count - 1 - i];
    }
    return count;
}

int32_t drop_first(const htn_domain*, const htn_state*, int32_t, const int32_t* feasible, int32_t count, int32_t,
                   int32_t* out_order, void*, void*) {
    for (int32_t i = 1; i < count; ++i) {
        out_order[i - 1] = feasible[i];
    }
    return count - 1;
}

int32_t failing_order(const htn_domain*, const htn_state*, int32_t, const int32_t*, int32_t, int32_t, int32_t*, void*,
                      void*) {
    return -5;
}

int32_t context_score(const htn_state*, void*, void* context, double* out_score) {
    *out_score = *static_cast<double*>(context);
    return 0;
}

int32_t failing_score(const htn_state*, void*, void*, double*) { return -2; }

}  // namespace

HTN_TEST(Capi_AbiVersion_IsFive) { HTN_CHECK(htn_abi_version() == 5); }

HTN_TEST(Capi_DepthFirstStrategy_KeepsPortOrder) {
    PickDomain d(3);
    htn_strategy* strategy = htn_strategy_create_depth_first();

    HTN_CHECK(d.order(strategy) == (std::vector<std::string>{"pick.m0", "pick.m1", "pick.m2"}));
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_RandomStrategySeed42_OrdersByTheSystemRandomDraws) {
    PickDomain d(3);
    htn_strategy* strategy = htn_strategy_create_random(42);

    HTN_CHECK(d.order(strategy) == (std::vector<std::string>{"pick.m2", "pick.m1", "pick.m0"}));
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_LastDraws_CopiesTheDrawsInInputOrder) {
    PickDomain d(3);
    htn_strategy* strategy = htn_strategy_create_random(42);
    d.order(strategy);
    double draws[3] = {};
    int32_t count = 0;
    const int32_t status = htn_strategy_last_draws(strategy, draws, 3, &count);

    HTN_CHECK(status == HTN_OK && count == 3 && draws[0] == 0.6681064659115423 && draws[1] == 0.14090729837348093
              && draws[2] == 0.12551828945312568);
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_LastDraws_SmallBuffer_ReturnsCapacityAndTheCount) {
    PickDomain d(3);
    htn_strategy* strategy = htn_strategy_create_random(1);
    d.order(strategy);
    int32_t count = 0;

    HTN_CHECK(htn_strategy_last_draws(strategy, nullptr, 0, &count) == HTN_ERR_CAPACITY && count == 3);
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_LastDraws_OfAHeuristic_IsArgument) {
    htn_strategy* strategy = htn_strategy_create_declared_heuristic();
    int32_t count = 0;

    HTN_CHECK(htn_strategy_last_draws(strategy, nullptr, 0, &count) == HTN_ERR_ARGUMENT);
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_DeclaredHeuristic_OrdersByScoresAndKeepsTheLastScores) {
    PickDomain d(3);
    htn_value cost{};
    cost.kind = HTN_KIND_INT;
    cost.u.i = 9;
    htn_state_set(d.state, d.cost, &cost);
    htn_strategy* strategy = htn_strategy_create_declared_heuristic();
    htn_heuristic_add_key(strategy, "pick.m0", "cost");
    htn_heuristic_add_constant(strategy, "pick.m1", 5.0);
    const auto ordered = d.order(strategy);
    double scores[3] = {};
    int32_t count = 0;
    htn_strategy_last_scores(strategy, scores, 3, &count);

    HTN_CHECK(ordered == (std::vector<std::string>{"pick.m2", "pick.m1", "pick.m0"}) && count == 3 && scores[0] == 0.0
              && scores[1] == 5.0 && scores[2] == 9.0);
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_CallbackScore_ReceivesTheContext) {
    PickDomain d(2);
    htn_strategy* strategy = htn_strategy_create_declared_heuristic();
    htn_heuristic_add_callback(strategy, "pick.m0", context_score, nullptr);
    double context = 3.0;

    HTN_CHECK(d.order(strategy, &context) == (std::vector<std::string>{"pick.m1", "pick.m0"}));
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_FailingCallbackScore_ReportsCallbackWithTheMethodAndCode) {
    PickDomain d(2);
    htn_strategy* strategy = htn_strategy_create_declared_heuristic();
    htn_heuristic_add_callback(strategy, "pick.m1", failing_score, nullptr);
    const auto ordered = d.order(strategy);
    htn_error error{};
    htn_strategy_last_error(strategy, &error);

    HTN_CHECK(ordered == (std::vector<std::string>{"error " + std::to_string(HTN_ERR_CALLBACK)}) && error.a == -2
              && error.element == d.methods[1] && error.element_kind == HTN_ELEMENT_METHOD);
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_MissingScoreKey_ReportsMissingKeyWithTheCoreMessage) {
    PickDomain d(1);
    htn_strategy* strategy = htn_strategy_create_declared_heuristic();
    htn_heuristic_add_key(strategy, "pick.m0", "cost");
    const auto ordered = d.order(strategy);

    HTN_CHECK(ordered == (std::vector<std::string>{"error " + std::to_string(HTN_ERR_MISSING_KEY)})
              && last_message(strategy) == "Score key 'cost' is missing from the world state.");
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_BlankScoreKey_IsArgumentNamingTheKey) {
    htn_strategy* strategy = htn_strategy_create_declared_heuristic();
    const int32_t status = htn_heuristic_add_key(strategy, "pick.m0", "  ");
    htn_error error{};
    htn_strategy_last_error(strategy, &error);

    HTN_CHECK(status == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_SCORE_KEY
              && last_message(strategy) == "The score key must not be blank");
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_NullScoreFunction_IsArgumentNamingTheScores) {
    htn_strategy* strategy = htn_strategy_create_declared_heuristic();
    const int32_t status = htn_heuristic_add_callback(strategy, "pick.m0", nullptr, nullptr);
    htn_error error{};
    htn_strategy_last_error(strategy, &error);

    HTN_CHECK(status == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_SCORES
              && last_message(strategy) == "Score of method 'pick.m0' is null.");
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_AddScoreToARandomStrategy_IsArgument) {
    htn_strategy* strategy = htn_strategy_create_random(1);

    HTN_CHECK(htn_heuristic_add_constant(strategy, "pick.m0", 1.0) == HTN_ERR_ARGUMENT);
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_ScoredIds_ListsTheDeclaredIdsInOrder) {
    htn_strategy* strategy = htn_strategy_create_declared_heuristic();
    htn_heuristic_add_constant(strategy, "pick.m1", 1.0);
    htn_heuristic_add_constant(strategy, "pick.m0", 1.0);
    char buffer[32];
    int32_t length = 0;
    htn_heuristic_scored_id_utf8(strategy, 1, buffer, 32, &length);

    HTN_CHECK(htn_heuristic_scored_count(strategy) == 2 && std::string(buffer) == "pick.m0");
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_FindUnknownMethodIds_PacksTheSortedIds) {
    PickDomain d(1);
    htn_strategy* strategy = htn_strategy_create_declared_heuristic();
    htn_heuristic_add_constant(strategy, "pick.zz", 1.0);
    htn_heuristic_add_constant(strategy, "pick.m0", 1.0);
    htn_heuristic_add_constant(strategy, "pick.a", 1.0);
    char buffer[64];
    int32_t length = 0;
    int32_t count = 0;
    const int32_t status = htn_heuristic_find_unknown_method_ids(strategy, d.domain, buffer, 64, &length, &count);

    HTN_CHECK(status == HTN_OK && count == 2 && length == 15 && std::memcmp(buffer, "pick.a\0pick.zz\0", 15) == 0);
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_FindUnknownMethodIds_SmallBuffer_ReturnsCapacityAndTheLength) {
    PickDomain d(1);
    htn_strategy* strategy = htn_strategy_create_declared_heuristic();
    htn_heuristic_add_constant(strategy, "pick.zz", 1.0);
    int32_t length = 0;
    int32_t count = 0;

    HTN_CHECK(htn_heuristic_find_unknown_method_ids(strategy, d.domain, nullptr, 0, &length, &count) == HTN_ERR_CAPACITY
              && length == 8 && count == 1);
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_CallbackStrategy_ReturnsItsOrder) {
    PickDomain d(3);
    int calls = 0;
    htn_strategy* strategy = htn_strategy_create_callback("ReverseStrategy", reverse_order, &calls);

    HTN_CHECK(d.order(strategy) == (std::vector<std::string>{"pick.m2", "pick.m1", "pick.m0"}) && calls == 1);
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_CallbackStrategyDroppingAMethod_ReportsMethodOrderingWithTheCSharpMessage) {
    PickDomain d(3);
    htn_strategy* strategy = htn_strategy_create_callback("DropFirstStrategy", drop_first, nullptr);
    const auto ordered = d.order(strategy);
    htn_error error{};
    htn_strategy_last_error(strategy, &error);

    HTN_CHECK(ordered == (std::vector<std::string>{"error " + std::to_string(HTN_ERR_METHOD_ORDERING)})
              && error.element == d.compound && error.element_kind == HTN_ELEMENT_COMPOUND
              && last_message(strategy)
                     == "Strategy DropFirstStrategy returned an invalid order for task 'pick': expected a permutation "
                        "of [pick.m0, pick.m1, pick.m2], got [pick.m1, pick.m2].");
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_CallbackStrategyFailing_ReportsCallbackWithTheCode) {
    PickDomain d(2);
    htn_strategy* strategy = htn_strategy_create_callback("Failing", failing_order, nullptr);
    const auto ordered = d.order(strategy);
    htn_error error{};
    htn_strategy_last_error(strategy, &error);

    HTN_CHECK(ordered == (std::vector<std::string>{"error " + std::to_string(HTN_ERR_CALLBACK)}) && error.a == -5);
    htn_strategy_destroy(strategy);
}

HTN_TEST(Capi_CallbackStrategyWithoutFunction_IsNotCreated) {
    HTN_CHECK(htn_strategy_create_callback("Nothing", nullptr, nullptr) == nullptr);
}

HTN_TEST(Capi_StrategyOrderOnAStateOfAnotherDomain_IsArgument) {
    PickDomain d(2);
    PickDomain other(2);
    htn_strategy* strategy = htn_strategy_create_depth_first();
    int32_t out[2] = {};

    HTN_CHECK(htn_strategy_order(strategy, d.domain, other.state, d.compound, d.methods.data(), 2, 0, nullptr, out)
              == HTN_ERR_ARGUMENT);
    htn_strategy_destroy(strategy);
}
