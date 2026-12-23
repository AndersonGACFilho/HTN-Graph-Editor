// Free logic inside the task model (#59, C# FreeLogicDomainTests).
#include <memory>
#include <string>
#include <vector>

#include "domain_support.hpp"
#include "htn/domain.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"

using htn::EffectType;
using htn::FreeLogicKind;
using htn::Status;
using htn_test::Graph;

namespace {

// The primitive "step" with a custom effect set "Done" writing done = true.
std::unique_ptr<htn::Domain> primitive(EffectType type) {
    Graph g;
    const htn::KeyId done = g.key("done");
    const int32_t set = g.effect_set(htn_test::custom("Done", type, std::make_shared<htn_test::SetsTrue>(done)));
    const int32_t step = g.primitive("step", "step", "test.step", {}, {set});
    const int32_t work = g.compound("work", "work");
    g.attach(work, g.method("work.go", "go", {}, {Graph::p(step)}));
    return g.domain("d", "d", {work});
}

// work.a [first] -> step and work.b [second] -> step.
std::vector<std::string> problems_with(Graph& g, int32_t first, int32_t second, std::unique_ptr<htn::Domain>& domain) {
    const int32_t step = g.primitive("step", "step", "test.step");
    const int32_t work = g.compound("work", "work");
    g.attach(work, g.method("work.a", "a", {first}, {Graph::p(step)}));
    g.attach(work, g.method("work.b", "b", {second}, {Graph::p(step)}));
    std::vector<std::string> problems;
    g.create("d", "d", {work}, domain, problems);
    return problems;
}

htn::Constraint low_health(htn::KeyId health) {
    htn::Constraint out;
    htn::ErrorInfo error;
    htn::Constraint::make_opaque("Low Health", std::make_shared<htn_test::BelowCheck>(health, 30.0),
                                 FreeLogicKind::Class, "Game.Npc.LowHealth", 0, out, error);
    return out;
}

}  // namespace

HTN_TEST(ApplyExecutionEffects_PlanAndExecuteCustom_IsApplied) {
    const auto domain = primitive(EffectType::PlanAndExecute);
    htn::WorldState state(domain->symbols());
    htn::ErrorInfo error;
    domain->apply_execution_effects(0, state, nullptr, error);
    HTN_CHECK(state.has(0));
}

HTN_TEST(ApplyExecutionEffects_PlanOnlyCustom_IsSkipped) {
    const auto domain = primitive(EffectType::PlanOnly);
    htn::WorldState state(domain->symbols());
    htn::ErrorInfo error;
    domain->apply_execution_effects(0, state, nullptr, error);
    HTN_CHECK(!state.has(0));
}

HTN_TEST(IsFeasible_FailingCustomInvariant_IsFalse) {
    Graph g;
    const int32_t never = g.constraint(htn_test::custom("Never", std::make_shared<htn_test::FixedCheck>(0)));
    const int32_t work = g.compound("work", "work");
    g.attach(work, g.method("work.go", "go", {}, {Graph::p(g.primitive("step", "step", "test.step"))}, {never}));
    const auto domain = g.domain("d", "d", {work});
    htn::WorldState state(domain->symbols());
    bool feasible = true;
    htn::ErrorInfo error;
    domain->is_feasible(0, state, nullptr, feasible, error);
    HTN_CHECK(!feasible);
}

HTN_TEST(Constructor_SameClassInTwoMethods_KeepsOneConstraint) {
    Graph g;
    const htn::KeyId health = g.key("Health");
    const int32_t first = g.constraint(low_health(health));
    const int32_t second = g.constraint(low_health(health));
    std::unique_ptr<htn::Domain> domain;
    problems_with(g, first, second, domain);
    HTN_CHECK(domain != nullptr && domain->constraints().size() == 1);
}

HTN_TEST(Constructor_TwoCapturingLambdasSameName_ThrowsDomainDefinitionException) {
    Graph g;
    const htn::KeyId health = g.key("Health");
    const int32_t below_20 = g.constraint(
        htn_test::custom("Health Below", std::make_shared<htn_test::BelowCheck>(health, 20.0), "/src/Domain.cs", 9));
    const int32_t below_50 = g.constraint(
        htn_test::custom("Health Below", std::make_shared<htn_test::BelowCheck>(health, 50.0), "/src/Domain.cs", 9));
    std::unique_ptr<htn::Domain> domain;
    HTN_CHECK(problems_with(g, below_20, below_50, domain)
              == std::vector<std::string>{"Two different constraints named 'Health Below'"});
}
