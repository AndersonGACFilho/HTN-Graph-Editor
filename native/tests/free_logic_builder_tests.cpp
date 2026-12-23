// The builder with free logic (#59, C# FreeLogicBuilderTests). The C# tests bind lambda actions with
// Do(tick); actions are not native yet, so these bind action IDs instead (only the action differs).
#include <memory>
#include <string>
#include <string_view>

#include "domain_support.hpp"
#include "htn/builder.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"

using htn::DomainBuilder;
using htn::EffectType;
using htn::FreeLogicKind;
using htn::Status;

namespace {

// "Has A or B": HasA or HasB is true, the keys looked up by name in the state's own domain.
class EitherKey final : public htn::ConstraintLogic {
public:
    int32_t check(const htn::WorldState& state, void*) const override {
        for (const char* name : {"HasA", "HasB"}) {
            const int32_t key = state.symbols().keys.find(name);
            const htn::Value* value = key >= 0 ? state.find(key) : nullptr;
            if (value != nullptr && value->strict_equals(htn::Value::from_bool(true))) {
                return 1;
            }
        }
        return 0;
    }

    bool equals(const htn::ConstraintLogic& other) const override { return &other == this; }
};

htn::Constraint low_health() {
    htn::Constraint out;
    htn::ErrorInfo error;
    htn::Constraint::make_opaque("Low Health", std::make_shared<htn_test::FixedCheck>(1), FreeLogicKind::Class,
                                 "Game.Npc.LowHealth", 0, out, error);
    return out;
}

htn::EffectSet heal(htn::KeyId health) {
    htn::EffectSet out;
    htn::ErrorInfo error;
    htn::EffectSet::make_opaque("Heal", static_cast<int32_t>(EffectType::PlanAndExecute),
                                std::make_shared<htn_test::SetsTrue>(health), FreeLogicKind::Class, "Game.Npc.Heal", 0,
                                out, error);
    return out;
}

const std::shared_ptr<const htn::ConstraintLogic>& has_a_or_b() {
    static const std::shared_ptr<const htn::ConstraintLogic> logic = std::make_shared<EitherKey>();
    return logic;
}

std::unique_ptr<htn::Domain> combat() {
    DomainBuilder b("Combat");
    b.compound("fight")
        .method("swing")
        .condition(htn_test::custom("Has A or B", has_a_or_b(), "/src/Combat.cs", 12))
        .action("hit")
        .do_action("test.hit");
    return htn_test::build(b);
}

const htn::Constraint& included(const htn::Domain& domain) {
    return domain.constraints().at(domain.constraints().find("Combat/Has A or B"));
}

std::unique_ptr<htn::Domain> npc_including_combat() {
    const auto source = combat();
    DomainBuilder b("Npc");
    b.include(*source);
    b.compound("work").method("go").action("step").do_action("test.step");
    return htn_test::build(b);
}

}  // namespace

HTN_TEST(Condition_ConstraintClass_AddsOpaquePrecondition) {
    DomainBuilder b("Npc");
    b.compound("work").method("go").condition(low_health()).action("step").do_action("test.step");
    const auto domain = htn_test::build(b);
    HTN_CHECK(domain->constraints().at(domain->method(0).preconditions[0]).is_opaque());
}

HTN_TEST(Invariant_ConstraintClass_AddsOpaqueInvariant) {
    DomainBuilder b("Npc");
    b.compound("work").method("go").invariant(low_health()).action("step").do_action("test.step");
    const auto domain = htn_test::build(b);
    HTN_CHECK(domain->constraints().at(domain->method(0).invariants[0]).is_opaque());
}

HTN_TEST(PrimitiveCondition_ConstraintClass_AddsOpaquePrecondition) {
    DomainBuilder b("Npc");
    b.compound("work").method("go").action("step").do_action("test.step").condition(low_health());
    const auto domain = htn_test::build(b);
    HTN_CHECK(domain->constraints().at(domain->primitive(0).preconditions[0]).is_opaque());
}

HTN_TEST(Effect_EffectClass_AddsOpaqueEffectSet) {
    DomainBuilder b("Npc");
    const htn::KeyId health = b.key("Health");
    b.compound("work").method("go").action("step").do_action("test.step").effect(heal(health));
    const auto domain = htn_test::build(b);
    HTN_CHECK(domain->effect_sets().at(domain->primitive(0).effect_sets[0]).is_opaque());
}

HTN_TEST(Condition_NullConstraintClass_ThrowsArgumentNullException) {
    htn::DomainRecorder recorder("Npc", std::nullopt);
    int32_t object = -1;
    HTN_CHECK(
        recorder.new_opaque_constraint("Low Health", nullptr, FreeLogicKind::Class, "Game.Npc.LowHealth", 0, object)
            == Status::Argument
        && recorder.last_error().argument == htn::ArgumentKind::Logic);
}

HTN_TEST(Condition_RegisteredCustomByName_Resolves) {
    DomainBuilder b("Npc");
    b.add_constraint(htn_test::custom("Has A or B", std::make_shared<htn_test::FixedCheck>(1)));
    b.compound("work").method("go").condition("Has A or B").action("step").do_action("test.step");
    const auto domain = htn_test::build(b);
    HTN_CHECK(domain->constraints().at(domain->method(0).preconditions[0]).is_opaque());
}

HTN_TEST(Include_CustomConstraint_QualifiesName) {
    HTN_CHECK(included(*npc_including_combat()).name() == "Combat/Has A or B");
}

HTN_TEST(Include_CustomConstraint_KeepsOrigin) {
    const auto source = combat();
    const auto domain = npc_including_combat();
    HTN_CHECK(
        included(*domain).origin().equals(source->constraints().at(source->constraints().find("Has A or B")).origin()));
}

HTN_TEST(Include_CustomConstraint_KeepsLogic) {
    DomainBuilder b("Npc");
    b.key("HasB");
    const auto source = combat();
    b.include(*source);
    const auto domain = htn_test::build(b);
    htn::WorldState state(domain->symbols());
    state.set(domain->symbols().keys.find("HasB"), htn::Value::from_bool(true));
    bool satisfied = false;
    htn::ErrorInfo error;
    included(*domain).is_satisfied(state, nullptr, satisfied, error);
    HTN_CHECK(satisfied);
}
