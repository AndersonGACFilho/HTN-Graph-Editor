// Domains (#11 rule 12, C# DomainTests): discovery order, duplicate and conflict problems and
// lookups. Constructor_Built_FreezesCompounds is C#-only (native domains copy their definition).
#include <memory>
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

struct Combat {
    Graph g;
    int32_t has_ammo = -1;
    int32_t has_no_ammo = -1;

    Combat() {
        const htn::KeyId ammo = g.key("Ammo");
        has_ammo = g.named("Has Ammo", [&](htn::ConditionListBuilder& c) { c.greater(ammo, Value::from_int(0)); });
        has_no_ammo =
            g.named("Has No Ammo", [&](htn::ConditionListBuilder& c) { c.less_or_equal(ammo, Value::from_int(0)); });
    }

    // attack.fire [Has Ammo] -> aim, shoot, attack; attack.reload [Has No Ammo] -> reload.
    std::unique_ptr<htn::Domain> recursive() {
        const int32_t attack = g.compound("attack", "Attack", true);
        const int32_t aim = g.primitive("aim", "Aim", "htn.aim");
        const int32_t shoot = g.primitive("shoot", "Shoot", "htn.shoot");
        const int32_t reload = g.primitive("reload", "Reload", "htn.reload");
        g.attach(attack,
                 g.method("attack.fire", "Fire", {has_ammo}, {Graph::p(aim), Graph::p(shoot), Graph::c(attack)}));
        g.attach(attack, g.method("attack.reload", "Reload", {has_no_ammo}, {Graph::p(reload)}));
        return g.domain("combat", "Combat", {attack});
    }
};

std::vector<std::string> problems_of(Graph& g, std::vector<int32_t> declared) {
    std::unique_ptr<htn::Domain> domain;
    std::vector<std::string> problems;
    g.create("d", "D", std::move(declared), domain, problems);
    return problems;
}

}  // namespace

HTN_TEST(Constructor_RecursiveCompound_Builds) {
    Combat combat;
    const auto domain = combat.recursive();
    HTN_CHECK(htn_test::ids(domain->primitives()) == (std::vector<std::string>{"aim", "shoot", "reload"}));
}

HTN_TEST(Compounds_NestedCompound_AppendedAfterDeclared) {
    Graph g;
    const int32_t inner = g.compound("inner", "Inner");
    g.attach(inner, g.method("inner.go", "inner.go", {}, {Graph::p(g.primitive("step", "Step"))}));
    const int32_t root = g.compound("root", "Root");
    g.attach(root, g.method("root.go", "root.go", {}, {Graph::c(inner)}));
    const int32_t other = g.compound("other", "Other");
    const auto domain = g.domain("d", "D", {root, other});
    HTN_CHECK(htn_test::ids(domain->compounds()) == (std::vector<std::string>{"root", "other", "inner"}));
}

HTN_TEST(Primitives_ReusedPrimitive_ListedOnce) {
    Graph g;
    const int32_t step = g.primitive("step", "Step");
    const int32_t root = g.compound("root", "Root");
    g.attach(root, g.method("root.a", "root.a", {}, {Graph::p(step), Graph::p(step)}));
    g.attach(root, g.method("root.b", "root.b", {}, {Graph::p(step)}));
    HTN_CHECK(htn_test::ids(g.domain("d", "D", {root})->primitives()) == std::vector<std::string>{"step"});
}

HTN_TEST(Primitives_DiscoveryOrder_FollowsPorts) {
    Graph g;
    const int32_t inner = g.compound("inner", "Inner");
    g.attach(inner, g.method("inner.go", "inner.go", {}, {Graph::p(g.primitive("third", "Third"))}));
    const int32_t root = g.compound("root", "Root");
    g.attach(root, g.method("root.a", "root.a", {}, {Graph::p(g.primitive("first", "First")), Graph::c(inner)}));
    g.attach(root, g.method("root.b", "root.b", {}, {Graph::p(g.primitive("second", "Second"))}));
    HTN_CHECK(htn_test::ids(g.domain("d", "D", {root})->primitives())
              == (std::vector<std::string>{"first", "second", "third"}));
}

HTN_TEST(Methods_TwoCompounds_ListedCompoundByCompound) {
    Graph g;
    const int32_t first = g.compound("first", "First");
    g.attach(first, g.method("first.a", "first.a"));
    g.attach(first, g.method("first.b", "first.b"));
    const int32_t second = g.compound("second", "Second");
    g.attach(second, g.method("second.a", "second.a"));
    HTN_CHECK(htn_test::ids(g.domain("d", "D", {second, first})->methods())
              == (std::vector<std::string>{"second.a", "first.a", "first.b"}));
}

HTN_TEST(Constructor_TwoCompoundsSameId_ThrowsDomainDefinitionException) {
    Graph g;
    const int32_t a = g.compound("a", "A");
    const int32_t other = g.compound("a", "Other A");
    HTN_CHECK(problems_of(g, {a, other}) == std::vector<std::string>{"Duplicate compound ID 'a'"});
}

HTN_TEST(Constructor_TwoPrimitivesSameId_ThrowsDomainDefinitionException) {
    Graph g;
    const int32_t root = g.compound("root", "Root");
    g.attach(root, g.method("root.go", "root.go", {},
                            {Graph::p(g.primitive("step", "Step")), Graph::p(g.primitive("step", "Step"))}));
    HTN_CHECK(problems_of(g, {root}) == std::vector<std::string>{"Duplicate primitive ID 'step'"});
}

HTN_TEST(Constructor_SameMethodIdInTwoCompounds_ThrowsDomainDefinitionException) {
    Graph g;
    const int32_t first = g.compound("first", "First");
    g.attach(first, g.method("shared.go", "shared.go"));
    const int32_t second = g.compound("second", "Second");
    g.attach(second, g.method("shared.go", "shared.go"));
    HTN_CHECK(problems_of(g, {first, second}) == std::vector<std::string>{"Duplicate method ID 'shared.go'"});
}

HTN_TEST(Constructor_SameMethodObjectInTwoCompounds_ThrowsDomainDefinitionException) {
    Graph g;
    const int32_t method = g.method("shared.go", "shared.go");
    const int32_t first = g.compound("first", "First");
    g.attach(first, method);
    const int32_t second = g.compound("second", "Second");
    g.attach(second, method);
    HTN_CHECK(problems_of(g, {first, second}) == std::vector<std::string>{"Duplicate method ID 'shared.go'"});
}

HTN_TEST(Constructor_CompoundAndPrimitiveSameId_Builds) {
    Graph g;
    const int32_t get_c = g.compound("get_c", "Get C");
    g.attach(get_c,
             g.method("get_c.direct", "get_c.direct", {}, {Graph::p(g.primitive("get_c", "Get C", "htn.get_c"))}));
    HTN_CHECK(g.domain("d", "D", {get_c}) != nullptr);
}

HTN_TEST(Constructor_TwoProblems_ListsBoth) {
    Graph g;
    const int32_t root = g.compound("root", "Root");
    g.attach(root, g.method("root.go", "root.go", {},
                            {Graph::p(g.primitive("step", "Step")), Graph::p(g.primitive("step", "Step"))}));
    const int32_t other = g.compound("root", "Other Root");
    HTN_CHECK(problems_of(g, {root, other})
              == (std::vector<std::string>{"Duplicate compound ID 'root'", "Duplicate primitive ID 'step'"}));
}

HTN_TEST(Constructor_InvalidDomainId_ThrowsDomainDefinitionException) {
    Graph g;
    std::unique_ptr<htn::Domain> domain;
    std::vector<std::string> problems;
    HTN_CHECK(g.create("combat/ai", "Combat", {}, domain, problems) == Status::Definition
              && problems
                     == std::vector<std::string>{"Invalid domain ID 'combat/ai': expected one segment of lowercase "
                                                 "letters, digits and underscores"});
}

HTN_TEST(Constructor_NoCompounds_Builds) {
    Graph g;
    const auto domain = g.domain("empty", "Empty", {});
    HTN_CHECK(domain != nullptr && domain->compounds().empty());
}

HTN_TEST(Constraints_LibraryAndUsedConstraint_ContainsBoth) {
    Combat combat;
    Graph& g = combat.g;
    const htn::KeyId u = g.key("u");
    const int32_t unused = g.named("Unused", [&](htn::ConditionListBuilder& c) { c.is(u, Value::from_int(1)); });
    const int32_t root = g.compound("root", "Root");
    g.attach(root, g.method("root.go", "Go", {combat.has_ammo}));
    std::unique_ptr<htn::Domain> domain;
    std::vector<std::string> problems;
    g.create("d", "D", {root}, domain, problems, {unused});
    HTN_CHECK(htn_test::constraint_names(*domain) == (std::vector<std::string>{"Unused", "Has Ammo"}));
}

HTN_TEST(Constraints_EqualConstraintsSameName_KeptOnce) {
    Combat combat;
    Graph& g = combat.g;
    const htn::KeyId ammo = g.key("Ammo");
    const int32_t again =
        g.named("Has Ammo", [&](htn::ConditionListBuilder& c) { c.greater(ammo, Value::from_int(0)); });
    const int32_t root = g.compound("root", "Root");
    g.attach(root, g.method("root.a", "A", {combat.has_ammo}));
    g.attach(root, g.method("root.b", "B", {again}));
    HTN_CHECK(g.domain("d", "D", {root})->constraints().size() == 1);
}

HTN_TEST(Constructor_DifferentConstraintsSameName_ThrowsDomainDefinitionException) {
    Combat combat;
    Graph& g = combat.g;
    const htn::KeyId ammo = g.key("Ammo");
    const int32_t other =
        g.named("Has Ammo", [&](htn::ConditionListBuilder& c) { c.greater(ammo, Value::from_int(5)); });
    const int32_t root = g.compound("root", "Root");
    g.attach(root, g.method("root.a", "A", {combat.has_ammo}));
    g.attach(root, g.method("root.b", "B", {other}));
    HTN_CHECK(problems_of(g, {root}) == std::vector<std::string>{"Two different constraints named 'Has Ammo'"});
}

HTN_TEST(Constructor_DifferentEffectSetsSameName_ThrowsDomainDefinitionException) {
    Graph g;
    const htn::KeyId a = g.key("a");
    const int32_t one =
        g.effects("Gain", EffectType::PlanOnly, [&](htn::EffectListBuilder& e) { e.set(a, Value::from_int(1)); });
    const int32_t two =
        g.effects("Gain", EffectType::PlanOnly, [&](htn::EffectListBuilder& e) { e.set(a, Value::from_int(2)); });
    const int32_t first = g.primitive("first", "First", std::nullopt, {}, {one});
    const int32_t second = g.primitive("second", "Second", std::nullopt, {}, {two});
    const int32_t root = g.compound("root", "Root");
    g.attach(root, g.method("root.go", "root.go", {}, {Graph::p(first), Graph::p(second)}));
    HTN_CHECK(problems_of(g, {root}) == std::vector<std::string>{"Two different effect sets named 'Gain'"});
}

HTN_TEST(GetMethod_KnownId_ReturnsMethod) {
    Combat combat;
    const auto domain = combat.recursive();
    int32_t method = -1;
    htn::ErrorInfo error;
    domain->get_method("attack.reload", method, error);
    HTN_CHECK(domain->method(method).id == "attack.reload");
}

HTN_TEST(GetCompound_UnknownId_ThrowsKeyNotFoundException) {
    Combat combat;
    const auto domain = combat.recursive();
    int32_t compound = -1;
    htn::ErrorInfo error;
    HTN_CHECK(domain->get_compound("defend", compound, error) == Status::NotFound
              && error.message == "Domain 'combat' has no compound 'defend'");
}

HTN_TEST(TryGetPrimitive_UnknownId_ReturnsFalse) {
    Combat combat;
    HTN_CHECK(combat.recursive()->find_primitive("jump") < 0);
}

HTN_TEST(GetOwner_Method_ReturnsItsCompound) {
    Combat combat;
    const auto domain = combat.recursive();
    HTN_CHECK(domain->compound(domain->method(domain->find_method("attack.fire")).compound).id == "attack");
}

HTN_TEST(GetOwner_ForeignMethod_ThrowsArgumentException) {
    Combat combat;
    const auto domain = combat.recursive();
    HTN_CHECK(!domain->is_method(static_cast<int32_t>(domain->methods().size())));
}

HTN_TEST(ToString_Domain_IsDomainAndId) {
    Combat combat;
    HTN_CHECK(combat.recursive()->to_string() == "Domain(combat)");
}
