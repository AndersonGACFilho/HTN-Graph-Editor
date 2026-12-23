// Including one domain into another under qualified IDs and names (#12 rule 30, C#
// DomainBuilderIncludeTests).
#include <memory>
#include <string>
#include <vector>

#include "domain_support.hpp"
#include "htn/builder.hpp"
#include "test_framework.hpp"

using htn::DomainBuilder;
using htn::EffectType;
using htn_test::num;

namespace {

std::unique_ptr<htn::Domain> combat() {
    DomainBuilder b("Combat");
    const htn::KeyId ammo = b.key("Ammo");
    b.compound("Attack")
        .behavior()
        .method("Fire", "attack.fire")
        .condition("Can Shoot", [&](htn::ConditionListBuilder& c) { c.greater(ammo, num(0)); })
        .action("Aim")
        .do_action("demo.aim")
        .end()
        .action("Shoot")
        .do_action("demo.shoot")
        .effect("Shoot", EffectType::PlanAndExecute, [&](htn::EffectListBuilder& e) { e.subtract(ammo, num(1)); })
        .end()
        .call("Attack")
        .end()
        .method("Reload")
        .condition("No Ammo", [&](htn::ConditionListBuilder& c) { c.less_or_equal(ammo, num(0)); })
        .action("Reload")
        .do_action("demo.reload")
        .effect("Refill", EffectType::PlanAndExecute, [&](htn::EffectListBuilder& e) { e.set(ammo, num(6)); })
        .end()
        .use_primitive("Aim")
        .end()
        .end();
    return htn_test::build(b);
}

std::unique_ptr<htn::Domain> host() {
    const auto included = combat();
    DomainBuilder b("Host");
    b.include(*included);
    return htn_test::build(b);
}

}  // namespace

HTN_TEST(Include_Compound_QualifiesId) { HTN_CHECK(host()->find_compound("combat/attack") >= 0); }

HTN_TEST(Include_Compound_QualifiesName) {
    const auto domain = host();
    HTN_CHECK(domain->compound(domain->find_compound("combat/attack")).name == "Combat/Attack");
}

HTN_TEST(Include_Method_QualifiesId) { HTN_CHECK(host()->find_method("combat/attack.fire") >= 0); }

HTN_TEST(Include_Method_KeepsName) {
    const auto domain = host();
    HTN_CHECK(domain->method(domain->find_method("combat/attack.fire")).name == "Fire");
}

HTN_TEST(Include_Primitive_QualifiesId) { HTN_CHECK(host()->find_primitive("combat/aim") >= 0); }

HTN_TEST(Include_Constraint_QualifiesName) { HTN_CHECK(host()->constraints().find("Combat/Can Shoot") >= 0); }

HTN_TEST(Include_WorldStateKeys_AreNotQualified) {
    const auto domain = host();
    const htn::Constraint& can_shoot = domain->constraints().at(domain->constraints().find("Combat/Can Shoot"));
    HTN_CHECK(can_shoot.conditions().size() == 1
              && domain->symbols().keys.text(can_shoot.conditions()[0].key) == "Ammo");
}

HTN_TEST(Include_ActionIds_AreNotQualified) {
    const auto domain = host();
    HTN_CHECK(domain->primitive(domain->find_primitive("combat/aim")).action_id == "demo.aim");
}

HTN_TEST(Include_RecursiveCompound_PointsToClone) {
    const auto domain = host();
    const auto& fire = domain->method(domain->find_method("combat/attack.fire"));
    HTN_CHECK(fire.subtasks.back() == (htn::TaskRef{htn::TaskKind::Compound, domain->find_compound("combat/attack")}));
}

HTN_TEST(Include_ReusedPrimitive_StaysShared) {
    const auto domain = host();
    const auto& reload = domain->method(domain->find_method("combat/attack.reload"));
    HTN_CHECK(reload.subtasks.back() == (htn::TaskRef{htn::TaskKind::Primitive, domain->find_primitive("combat/aim")}));
}

HTN_TEST(Include_NestedInclude_QualifiesTwice) {
    DomainBuilder movement_builder("Movement");
    movement_builder.compound("Walk").method("Step").action("Step").do_action("demo.step").end().end().end();
    const auto movement = htn_test::build(movement_builder);
    DomainBuilder combat_builder("Combat");
    combat_builder.include(*movement);
    const auto combat_domain = htn_test::build(combat_builder);
    DomainBuilder host_builder("Host");
    host_builder.include(*combat_domain);
    HTN_CHECK(htn_test::build(host_builder)->find_compound("combat/movement/walk") >= 0);
}

HTN_TEST(Include_SameDomainTwice_IsNoOp) {
    const auto included = combat();
    DomainBuilder b("Host");
    b.include(*included).include(*included);
    HTN_CHECK(htn_test::build(b)->compounds().size() == 1);
}

HTN_TEST(Include_TwoDomainsSameId_ReportsProblem) {
    const auto first = combat();
    const auto second = combat();
    DomainBuilder b("Host");
    b.include(*first).include(*second);
    HTN_CHECK(htn_test::reports(b, "Two included domains share the ID 'combat'"));
}

HTN_TEST(Include_CallByQualifiedName_Resolves) {
    const auto included = combat();
    DomainBuilder b("Host");
    b.include(*included);
    b.compound("Live").method("Fight").call("Combat/Attack");
    HTN_CHECK(htn_test::subtask_ids(*htn_test::build(b), "live.fight") == std::vector<std::string>{"combat/attack"});
}

HTN_TEST(Include_CallByQualifiedId_Resolves) {
    const auto included = combat();
    DomainBuilder b("Host");
    b.include(*included);
    b.compound("Live").method("Fight").call("combat/attack");
    HTN_CHECK(htn_test::subtask_ids(*htn_test::build(b), "live.fight") == std::vector<std::string>{"combat/attack"});
}

HTN_TEST(Include_Built_LeavesIncludedDomainUnchanged) {
    const auto included = combat();
    DomainBuilder b("Host");
    b.include(*included);
    htn_test::build(b);
    HTN_CHECK(htn_test::ids(included->methods()) == (std::vector<std::string>{"attack.fire", "attack.reload"}));
}

HTN_TEST(Include_Built_PlacesIncludedCompoundsAfterLocal) {
    const auto included = combat();
    DomainBuilder b("Host");
    b.include(*included);
    b.compound("Live");
    HTN_CHECK(htn_test::ids(htn_test::build(b)->compounds()) == (std::vector<std::string>{"live", "combat/attack"}));
}
