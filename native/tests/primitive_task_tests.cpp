// Primitive tasks (#11, C# PrimitiveTaskTests): construction checks, preconditions and the planning
// and execution effects. A primitive object is a PrimitiveDefinition reached from a compound.
#include <memory>
#include <optional>
#include <string>
#include <vector>

#include "domain_support.hpp"
#include "htn/domain.hpp"
#include "test_framework.hpp"

using htn::EffectType;
using htn::Status;
using htn::Value;
using htn_test::Graph;

namespace {

// The domain "d" whose compound "root" reaches the primitive through "root.go"; problems on failure.
std::unique_ptr<htn::Domain> reach(Graph& g, int32_t primitive, std::vector<std::string>* problems = nullptr) {
    const int32_t root = g.compound("root", "Root");
    g.attach(root, g.method("root.go", "Go", {}, {Graph::p(primitive)}));
    std::unique_ptr<htn::Domain> domain;
    std::vector<std::string> found;
    g.create("d", "D", {root}, domain, found);
    if (problems != nullptr) {
        *problems = found;
    }
    return domain;
}

std::unique_ptr<htn::Domain> get_c(EffectType type) {
    Graph g;
    const htn::KeyId has_c = g.key("HasC");
    const int32_t effects =
        g.effects("Has C", type, [&](htn::EffectListBuilder& e) { e.set(has_c, Value::from_bool(true)); });
    return reach(g, g.primitive("get_c", "Get C", "htn.get_c", {}, {effects}));
}

}  // namespace

HTN_TEST(Constructor_InvalidId_ThrowsDomainDefinitionException) {
    Graph g;
    std::vector<std::string> problems;
    reach(g, g.primitive("Get A", "Get A", "htn.get_a"), &problems);
    HTN_CHECK(problems
              == std::vector<std::string>{"Invalid task ID 'Get A': expected lowercase letters, digits and "
                                          "underscores, segments separated by '/'"});
}

HTN_TEST(Constructor_BlankName_ThrowsDomainDefinitionException) {
    Graph g;
    std::vector<std::string> problems;
    reach(g, g.primitive("get_a", " ", "htn.get_a"), &problems);
    HTN_CHECK(problems == std::vector<std::string>{"Blank name for primitive 'get_a'"});
}

HTN_TEST(Constructor_NullActionId_IsAllowed) {
    Graph g;
    const auto domain = reach(g, g.primitive("get_a", "Get A"));
    HTN_CHECK(domain != nullptr && !domain->primitive(0).has_action);
}

HTN_TEST(Constructor_BlankActionId_ThrowsDomainDefinitionException) {
    Graph g;
    std::vector<std::string> problems;
    reach(g, g.primitive("get_a", "Get A", "  "), &problems);
    HTN_CHECK(problems == std::vector<std::string>{"Blank action ID for primitive 'get_a'"});
}

HTN_TEST(Constructor_IdWithSpaces_IsTrimmed) {
    Graph g;
    const auto domain = reach(g, g.primitive("  get_a ", "Get A"));
    HTN_CHECK(domain != nullptr && domain->primitive(0).id == "get_a");
}

HTN_TEST(ArePreconditionsSatisfied_MissingKey_IsFalse) {
    Graph g;
    const htn::KeyId ammo = g.key("Ammo");
    const int32_t has_ammo =
        g.named("Has Ammo", [&](htn::ConditionListBuilder& c) { c.greater(ammo, Value::from_int(0)); });
    const auto domain = reach(g, g.primitive("shoot", "Shoot", std::nullopt, {has_ammo}));
    htn::WorldState state(domain->symbols());
    bool satisfied = true;
    htn::ErrorInfo error;
    domain->primitive_preconditions_satisfied(0, state, nullptr, satisfied, error);
    HTN_CHECK(!satisfied);
}

HTN_TEST(ApplyPlanningEffects_PlanOnlySet_IsApplied) {
    const auto domain = get_c(EffectType::PlanOnly);
    htn::WorldState state(domain->symbols());
    htn::ErrorInfo error;
    domain->apply_planning_effects(0, state, nullptr, error);
    HTN_CHECK(state.has(0));
}

HTN_TEST(ApplyExecutionEffects_PlanOnlySet_IsSkipped) {
    const auto domain = get_c(EffectType::PlanOnly);
    htn::WorldState state(domain->symbols());
    htn::ErrorInfo error;
    domain->apply_execution_effects(0, state, nullptr, error);
    HTN_CHECK(!state.has(0));
}

HTN_TEST(ApplyExecutionEffects_PlanAndExecuteSet_IsApplied) {
    const auto domain = get_c(EffectType::PlanAndExecute);
    htn::WorldState state(domain->symbols());
    htn::ErrorInfo error;
    domain->apply_execution_effects(0, state, nullptr, error);
    HTN_CHECK(state.has(0));
}
