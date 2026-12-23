// The primitive builder (#12, C# PrimitiveBuilderTests): action, preconditions and effects.
#include <functional>
#include <memory>
#include <string>

#include "domain_support.hpp"
#include "htn/builder.hpp"
#include "test_framework.hpp"

using htn::DomainBuilder;
using htn::EffectType;
using htn::Status;
using htn_test::num;

namespace {

// Builds "D" with attack.fire -> shoot, `declare` applied to shoot's builder; the domain and shoot's index.
std::unique_ptr<htn::Domain> build(const std::function<void(DomainBuilder&, htn::PrimitiveBuilder&)>& declare,
                                   int32_t& shoot) {
    DomainBuilder b("D");
    auto primitive = b.compound("Attack").method("Fire").action("Shoot");
    declare(b, primitive);
    auto domain = htn_test::build(b);
    shoot = domain == nullptr ? -1 : domain->find_primitive("shoot");
    return domain;
}

}  // namespace

HTN_TEST(Do_ActionId_BindsAction) {
    int32_t shoot = -1;
    const auto domain = build([](DomainBuilder&, htn::PrimitiveBuilder& p) { p.do_action("demo.aim"); }, shoot);
    HTN_CHECK(domain->primitive(shoot).has_action && domain->primitive(shoot).action_id == "demo.aim");
}

HTN_TEST(Do_CalledTwice_ThrowsInvalidOperationException) {
    DomainBuilder b("D");
    b.compound("Attack").method("Fire").action("Aim").do_action("demo.aim").do_action("demo.other");
    HTN_CHECK(b.status() == Status::InvalidOperation && b.error().message == "Primitive 'Aim' already has an action");
}

HTN_TEST(Build_NoDo_LeavesActionIdNull) {
    int32_t shoot = -1;
    const auto domain = build([](DomainBuilder&, htn::PrimitiveBuilder&) {}, shoot);
    HTN_CHECK(!domain->primitive(shoot).has_action);
}

HTN_TEST(Effect_EffectSetObject_AddsEffect) {
    int32_t shoot = -1;
    htn::EffectSet effect;
    const auto domain = build(
        [&](DomainBuilder& b, htn::PrimitiveBuilder& p) {
            const htn::KeyId ammo = b.key("Ammo");
            effect = htn_test::effects(b, "Shoot", EffectType::PlanOnly,
                                       [&](htn::EffectListBuilder& e) { e.subtract(ammo, num(1)); });
            p.effect(effect);
        },
        shoot);
    HTN_CHECK(domain->primitive(shoot).effect_sets.size() == 1
              && domain->effect_sets().at(domain->primitive(shoot).effect_sets[0]).equals(effect));
}

HTN_TEST(Effect_RegisteredName_ResolvesFromLibrary) {
    DomainBuilder b("D");
    const htn::KeyId ammo = b.key("Ammo");
    const auto effect = htn_test::effects(b, "Shoot", EffectType::PlanOnly,
                                          [&](htn::EffectListBuilder& e) { e.subtract(ammo, num(1)); });
    b.add_effect_set(effect);
    b.compound("Attack").method("Fire").action("Shoot").effect("Shoot");
    const auto domain = htn_test::build(b);
    const auto& shoot = domain->primitive(domain->find_primitive("shoot"));
    HTN_CHECK(shoot.effect_sets.size() == 1 && domain->effect_sets().at(shoot.effect_sets[0]).equals(effect));
}

HTN_TEST(Effect_InlineDefinition_UsesGivenType) {
    int32_t shoot = -1;
    const auto domain = build(
        [](DomainBuilder& b, htn::PrimitiveBuilder& p) {
            const htn::KeyId ammo = b.key("Ammo");
            p.effect("Refill", EffectType::PlanAndExecute, [&](htn::EffectListBuilder& e) { e.set(ammo, num(6)); });
        },
        shoot);
    HTN_CHECK(domain->effect_sets().at(domain->primitive(shoot).effect_sets[0]).type() == EffectType::PlanAndExecute);
}

HTN_TEST(Effect_UnknownName_ReportsProblem) {
    DomainBuilder b("D");
    b.compound("Attack").method("Fire").action("Shoot").effect("Missing");
    HTN_CHECK(htn_test::reports(b, "Primitive 'shoot' references unknown effect set 'Missing'"));
}

HTN_TEST(Condition_InlineDefinition_AddsPrecondition) {
    int32_t shoot = -1;
    const auto domain = build(
        [](DomainBuilder& b, htn::PrimitiveBuilder& p) {
            const htn::KeyId ammo = b.key("Ammo");
            p.condition("Has Ammo", [&](htn::ConditionListBuilder& c) { c.greater(ammo, num(0)); });
        },
        shoot);
    HTN_CHECK(domain->constraints().at(domain->primitive(shoot).preconditions[0]).name() == "Has Ammo");
}
