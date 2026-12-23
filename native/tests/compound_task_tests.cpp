// Compound tasks (#11, C# CompoundTaskTests): methods in port order, recursion and feasible methods.
// AddMethod_AfterDomainBuilt is C#-only: a native domain copies its definition and has no mutation.
#include <memory>
#include <string>
#include <vector>

#include "allocation_counter.hpp"
#include "domain_support.hpp"
#include "htn/domain.hpp"
#include "test_framework.hpp"

using htn::Status;
using htn::Value;
using htn_test::Graph;

namespace {

// "pick" with methods pick.a, pick.b and pick.c, each requiring its key to be true.
std::unique_ptr<htn::Domain> three_methods() {
    Graph g;
    const int32_t pick = g.compound("pick", "Pick");
    for (const char* key : {"a", "b", "c"}) {
        const htn::KeyId id = g.key(key);
        const int32_t has =
            g.named(std::string("Has ") + key, [&](htn::ConditionListBuilder& c) { c.is(id, Value::from_bool(true)); });
        g.attach(pick, g.method(std::string("pick.") + key, key, {has}));
    }
    return g.domain("d", "D", {pick});
}

std::vector<std::string> method_ids(const htn::Domain& domain, const std::vector<int32_t>& methods) {
    std::vector<std::string> out;
    for (const int32_t m : methods) {
        out.push_back(domain.method(m).id);
    }
    return out;
}

}  // namespace

HTN_TEST(AddMethod_TwoMethods_KeepsPortOrder) {
    Graph g;
    const int32_t attack = g.compound("attack", "Attack");
    g.attach(attack, g.method("attack.fire", "Method"));
    g.attach(attack, g.method("attack.reload", "Method"));
    const auto domain = g.domain("d", "D", {attack});
    HTN_CHECK(method_ids(*domain, domain->compound(0).methods)
              == (std::vector<std::string>{"attack.fire", "attack.reload"}));
}

HTN_TEST(AddMethod_DuplicateIdInSameCompound_ThrowsDomainDefinitionException) {
    Graph g;
    const int32_t attack = g.compound("attack", "Attack");
    g.attach(attack, g.method("attack.fire", "Method"));
    g.attach(attack, g.method("attack.fire", "Method"));
    std::unique_ptr<htn::Domain> domain;
    std::vector<std::string> problems;
    HTN_CHECK(g.create("d", "D", {attack}, domain, problems) == Status::Definition
              && problems == std::vector<std::string>{"Duplicate method ID 'attack.fire' in compound 'attack'"});
}

HTN_TEST(AddMethod_SelfReference_IsAllowed) {
    Graph g;
    const int32_t attack = g.compound("attack", "Attack");
    g.attach(attack, g.method("attack.again", "Again", {}, {Graph::c(attack)}));
    HTN_CHECK(g.domain("d", "D", {attack}) != nullptr);
}

HTN_TEST(CollectFeasibleMethods_TwoFeasibleOfThree_ReturnsThemInPortOrder) {
    const auto domain = three_methods();
    htn::WorldState state(domain->symbols());
    state.set(0, Value::from_bool(true));
    state.set(2, Value::from_bool(true));
    std::vector<int32_t> feasible;
    htn::ErrorInfo error;
    domain->collect_feasible_methods(0, state, nullptr, feasible, error);
    HTN_CHECK(method_ids(*domain, feasible) == (std::vector<std::string>{"pick.a", "pick.c"}));
}

HTN_TEST(CollectFeasibleMethods_NonEmptyDestination_ClearsItFirst) {
    const auto domain = three_methods();
    htn::WorldState state(domain->symbols());
    std::vector<int32_t> feasible{2};
    htn::ErrorInfo error;
    domain->collect_feasible_methods(0, state, nullptr, feasible, error);
    HTN_CHECK(feasible.empty());
}

HTN_TEST(CollectFeasibleMethods_TypeErrorInCondition_ThrowsWorldValueException) {
    Graph g;
    const htn::KeyId a = g.key("a");
    const int32_t enough = g.named("Enough", [&](htn::ConditionListBuilder& c) { c.greater(a, Value::from_int(0)); });
    const int32_t pick = g.compound("pick", "Pick");
    g.attach(pick, g.method("pick.a", "A", {enough}));
    const auto domain = g.domain("d", "D", {pick});
    htn::WorldState state(domain->symbols());
    state.set(a, Value::from_bool(true));
    std::vector<int32_t> feasible;
    htn::ErrorInfo error;
    HTN_CHECK(domain->collect_feasible_methods(0, state, nullptr, feasible, error) == Status::Type);
}

HTN_TEST(CollectFeasibleMethods_FeasibleMethods_DoesNotAllocate) {
    const auto domain = three_methods();
    htn::WorldState state(domain->symbols());
    for (htn::KeyId key = 0; key < 3; ++key) {
        state.set(key, Value::from_bool(true));
    }
    std::vector<int32_t> feasible;
    htn::ErrorInfo error;
    domain->collect_feasible_methods(0, state, nullptr, feasible, error);
    const int64_t before = htn_test::allocation_count();
    domain->collect_feasible_methods(0, state, nullptr, feasible, error);
    HTN_CHECK(htn_test::allocation_count() == before);
}

HTN_TEST(IsBehavior_DefaultConstructor_IsFalse) {
    Graph g;
    const int32_t attack = g.compound("attack", "Attack");
    HTN_CHECK(!g.domain("d", "D", {attack})->compound(0).is_behavior);
}
