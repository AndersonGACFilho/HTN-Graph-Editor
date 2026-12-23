// The domain builder (#12, C# DomainBuilderTests): derived IDs, duplicates, problems and single use,
// with the guideline example and the combat example.
#include <memory>
#include <string>
#include <vector>

#include "domain_support.hpp"
#include "htn/builder.hpp"
#include "test_framework.hpp"

using htn::DomainBuilder;
using htn::EffectType;
using htn::Status;
using htn_test::named;
using htn_test::no;
using htn_test::yes;

namespace {

// The design guideline's example: mydomain, get_c, get_c.ja_tem_a_e_b, get_c.pegar_a_e_b.
std::unique_ptr<htn::Domain> guideline_example() {
    DomainBuilder b("MyDomain");
    const htn::KeyId has_a = b.key("HasA");
    const htn::KeyId has_b = b.key("HasB");
    const htn::KeyId has_c = b.key("HasC");
    const auto has_a_and_b =
        named(b, "Has A and B", [&](htn::ConditionListBuilder& c) { c.is(has_a, yes()).is(has_b, yes()); });
    const auto has_not_c = named(b, "Has NOT C", [&](htn::ConditionListBuilder& c) { c.is(has_c, no()); });
    const auto has_not_a_nor_b =
        named(b, "Has NOT A nor B", [&](htn::ConditionListBuilder& c) { c.is(has_a, no()).is(has_b, no()); });
    const auto gain = [&](const char* name, htn::KeyId key) {
        return htn_test::effects(b, name, EffectType::PlanAndExecute,
                                 [&](htn::EffectListBuilder& e) { e.set(key, yes()); });
    };
    const auto gain_a = gain("Has A", has_a);
    const auto gain_b = gain("Has B", has_b);
    const auto gain_c = gain("Has C", has_c);
    b.compound("Get C")
        .method("J\xC3\xA1 tem A e B")
        .condition(has_a_and_b)
        .condition(has_not_c)
        .action("Get C")
        .do_action("demo.get_c")
        .effect(gain_c)
        .end()
        .end()
        .method("Pegar A e B")
        .condition(has_not_a_nor_b)
        .action("Get A")
        .do_action("demo.get_a")
        .effect(gain_a)
        .end()
        .action("Get B")
        .do_action("demo.get_b")
        .effect(gain_b)
        .end()
        .end()
        .end();
    return htn_test::build(b);
}

}  // namespace

HTN_TEST(Build_GuidelineExample_DerivesDomainId) { HTN_CHECK(guideline_example()->id() == "mydomain"); }

HTN_TEST(Build_GuidelineExample_DerivesCompoundId) {
    const auto domain = guideline_example();
    HTN_CHECK(domain->compounds().size() == 1 && domain->compound(0).id == "get_c");
}

HTN_TEST(Build_GuidelineExample_DerivesMethodIdsFromCompound) {
    HTN_CHECK(htn_test::ids(guideline_example()->methods())
              == (std::vector<std::string>{"get_c.ja_tem_a_e_b", "get_c.pegar_a_e_b"}));
}

HTN_TEST(Build_GuidelineExample_CompoundAndPrimitiveShareId) {
    HTN_CHECK(htn_test::ids(guideline_example()->primitives())
              == (std::vector<std::string>{"get_c", "get_a", "get_b"}));
}

HTN_TEST(Build_ExplicitIds_UsesThem) {
    DomainBuilder b("Combat", "combat_ai");
    b.compound("Attack", "strike").method("Fire", "strike.fire").end().end();
    const auto domain = htn_test::build(b);
    HTN_CHECK(domain->methods().size() == 1 && domain->method(0).id == "strike.fire");
}

HTN_TEST(Build_NameWithoutDerivableId_ReportsProblem) {
    DomainBuilder b("D");
    b.compound("2nd Attack");
    HTN_CHECK(htn_test::reports(b, "Cannot derive an ID from compound name '2nd Attack'; pass an explicit id"));
}

HTN_TEST(Build_TwoCompoundsSameId_ReportsProblem) {
    DomainBuilder b("D");
    b.compound("Attack");
    b.compound("attack!");
    HTN_CHECK(htn_test::reports(b, "Compound ID 'attack' is declared twice"));
}

HTN_TEST(Build_TwoMethodsSameId_ReportsProblem) {
    DomainBuilder b("D");
    b.compound("Attack").method("Fire").end().method("fire!");
    HTN_CHECK(htn_test::reports(b, "Method ID 'attack.fire' is declared twice"));
}

HTN_TEST(Build_ActionDeclaredTwice_ReportsProblem) {
    DomainBuilder b("D");
    b.compound("Attack").method("Fire").action("Aim").end().action("Aim");
    HTN_CHECK(htn_test::reports(b, "Primitive 'aim' is declared twice; use UsePrimitive to reuse it"));
}

HTN_TEST(Build_ThreeProblems_ListsAllThree) {
    DomainBuilder b("D");
    b.compound("Attack").method("Fire").call("Defend").condition("Ready");
    b.compound("Attack");
    std::unique_ptr<htn::Domain> domain;
    HTN_CHECK(b.build(domain) == Status::Definition
              && b.problems()
                     == (std::vector<std::string>{"Compound ID 'attack' is declared twice",
                                                  "Method 'attack.fire' calls unknown compound 'Defend'",
                                                  "Method 'attack.fire' references unknown constraint 'Ready'"})
              && b.error().message
                     == "Domain definition is invalid:\n- Compound ID 'attack' is declared twice\n- Method "
                        "'attack.fire' calls unknown compound 'Defend'\n- Method 'attack.fire' references unknown "
                        "constraint 'Ready'");
}

HTN_TEST(Build_Twice_ThrowsInvalidOperationException) {
    htn::DomainRecorder recorder("D", std::nullopt);
    std::unique_ptr<htn::Domain> domain;
    recorder.build(domain);
    HTN_CHECK(recorder.build(domain) == Status::Frozen
              && recorder.last_error().message == "The builder has already built its domain");
}

HTN_TEST(Compound_AfterBuild_ThrowsInvalidOperationException) {
    htn::DomainRecorder recorder("D", std::nullopt);
    std::unique_ptr<htn::Domain> domain;
    recorder.build(domain);
    int32_t compound = -1;
    HTN_CHECK(recorder.declare_compound("Attack", std::nullopt, compound) == Status::Frozen);
}

HTN_TEST(Build_MissingEnd_StillRegistersDeclarations) {
    DomainBuilder b("D");
    b.compound("Attack").method("Fire").action("Aim");
    b.compound("Defend");
    HTN_CHECK(htn_test::ids(htn_test::build(b)->compounds()) == (std::vector<std::string>{"attack", "defend"}));
}

HTN_TEST(Behavior_Called_TagsCompound) {
    DomainBuilder b("D");
    b.compound("Attack").behavior().end();
    HTN_CHECK(htn_test::build(b)->compound(0).is_behavior);
}

// Constructor and argument checks the C# builder makes at the call.
HTN_TEST(Constructor_BlankName_ThrowsArgumentException) {
    DomainBuilder b("  ");
    HTN_CHECK(b.status() == Status::Argument && b.error().message == "Name must not be blank"
              && b.error().argument == htn::ArgumentKind::Name);
}

HTN_TEST(UsePrimitive_BlankName_ThrowsArgumentException) {
    DomainBuilder b("D");
    b.compound("Attack").method("Fire").use_primitive(" ");
    HTN_CHECK(b.status() == Status::Argument && b.error().argument == htn::ArgumentKind::NameOrId);
}

// The #12 combat example: attack.fire -> [aim, shoot, attack]; attack.reload -> [reload, aim], one aim.
HTN_TEST(Build_CombatExample_SharesTheReusedPrimitive) {
    DomainBuilder b("Combat");
    const htn::KeyId ammo = b.key("Ammo");
    b.compound("Attack")
        .behavior()
        .method("Fire", "attack.fire")
        .condition("Can Shoot", [&](htn::ConditionListBuilder& c) { c.greater(ammo, htn_test::num(0)); })
        .action("Aim")
        .do_action("demo.aim")
        .end()
        .action("Shoot")
        .do_action("demo.shoot")
        .effect("Shoot", EffectType::PlanAndExecute,
                [&](htn::EffectListBuilder& e) { e.subtract(ammo, htn_test::num(1)); })
        .end()
        .call("Attack")
        .end()
        .method("Reload")
        .condition("No Ammo", [&](htn::ConditionListBuilder& c) { c.less_or_equal(ammo, htn_test::num(0)); })
        .action("Reload")
        .do_action("demo.reload")
        .effect("Refill", EffectType::PlanAndExecute, [&](htn::EffectListBuilder& e) { e.set(ammo, htn_test::num(6)); })
        .end()
        .use_primitive("Aim")
        .end()
        .end();
    const auto domain = htn_test::build(b);
    const auto& fire = domain->method(domain->find_method("attack.fire"));
    const auto& reload = domain->method(domain->find_method("attack.reload"));
    HTN_CHECK(htn_test::subtask_ids(*domain, "attack.fire") == (std::vector<std::string>{"aim", "shoot", "attack"})
              && htn_test::subtask_ids(*domain, "attack.reload") == (std::vector<std::string>{"reload", "aim"})
              && reload.subtasks[1] == fire.subtasks[0]);
}
