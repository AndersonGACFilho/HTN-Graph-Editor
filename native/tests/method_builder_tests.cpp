// The method builder (#12 rules 23 to 28, C# MethodBuilderTests): ports, calls, reuse and constraint
// references. Task(ITask) is C#-only (prebuilt task objects), so its two tests are not ported.
#include <memory>
#include <string>
#include <vector>

#include "domain_support.hpp"
#include "htn/builder.hpp"
#include "test_framework.hpp"

using htn::DomainBuilder;
using htn_test::named;
using htn_test::no;
using htn_test::yes;

namespace {

const htn::Constraint& precondition(const htn::Domain& domain, const char* method, std::size_t index = 0) {
    return domain.constraints().at(domain.method(domain.find_method(method)).preconditions[index]);
}

const htn::Constraint& invariant(const htn::Domain& domain, const char* method) {
    return domain.constraints().at(domain.method(domain.find_method(method)).invariants[0]);
}

}  // namespace

HTN_TEST(Build_SubtaskCalls_KeepPortOrder) {
    DomainBuilder b("D");
    b.compound("Attack").method("Fire").action("Aim").end().action("Shoot").end().call("Attack");
    HTN_CHECK(htn_test::subtask_ids(*htn_test::build(b), "attack.fire")
              == (std::vector<std::string>{"aim", "shoot", "attack"}));
}

HTN_TEST(Build_ConditionsInterleavedWithSubtasks_DoNotChangePorts) {
    DomainBuilder b("D");
    const htn::KeyId ready = b.key("ready");
    b.compound("Attack")
        .method("Fire")
        .action("Aim")
        .end()
        .condition("Ready", [&](htn::ConditionListBuilder& c) { c.is(ready, yes()); })
        .action("Shoot");
    HTN_CHECK(htn_test::subtask_ids(*htn_test::build(b), "attack.fire") == (std::vector<std::string>{"aim", "shoot"}));
}

HTN_TEST(Call_OwnCompound_BuildsRecursion) {
    DomainBuilder b("D");
    b.compound("Attack").method("Again").call("Attack");
    const auto domain = htn_test::build(b);
    const std::vector<htn::TaskRef> expected{htn::TaskRef{htn::TaskKind::Compound, domain->find_compound("attack")}};
    HTN_CHECK(domain->method(domain->find_method("attack.again")).subtasks == expected);
}

HTN_TEST(Call_CompoundDeclaredLater_Resolves) {
    DomainBuilder b("D");
    b.compound("Live").method("Defend").call("Defend");
    b.compound("Defend");
    HTN_CHECK(htn_test::subtask_ids(*htn_test::build(b), "live.defend") == std::vector<std::string>{"defend"});
}

HTN_TEST(Call_ById_Resolves) {
    DomainBuilder b("D");
    b.compound("Live").method("Defend").call("guard");
    b.compound("Defend", "guard");
    HTN_CHECK(htn_test::subtask_ids(*htn_test::build(b), "live.defend") == std::vector<std::string>{"guard"});
}

HTN_TEST(Call_UnknownCompound_ReportsProblem) {
    DomainBuilder b("D");
    b.compound("Live").method("Defend").call("Defend");
    HTN_CHECK(htn_test::reports(b, "Method 'live.defend' calls unknown compound 'Defend'"));
}

HTN_TEST(Call_AmbiguousName_ReportsProblem) {
    DomainBuilder b("D");
    b.compound("Live").method("Go").call("Move");
    b.compound("Move", "move_fast");
    b.compound("Move", "move_slow");
    HTN_CHECK(htn_test::reports(b, "Call 'Move' in method 'live.go' is ambiguous: move_fast, move_slow"));
}

HTN_TEST(UsePrimitive_DeclaredInOtherMethod_ReusesSameInstance) {
    DomainBuilder b("D");
    auto attack = b.compound("Attack");
    attack.method("Fire").action("Aim");
    attack.method("Reload").use_primitive("Aim");
    const auto domain = htn_test::build(b);
    HTN_CHECK(domain->method(domain->find_method("attack.reload")).subtasks
              == domain->method(domain->find_method("attack.fire")).subtasks);
}

HTN_TEST(UsePrimitive_UnknownName_ReportsProblem) {
    DomainBuilder b("D");
    b.compound("Attack").method("Reload").use_primitive("Aim");
    HTN_CHECK(htn_test::reports(b, "Method 'attack.reload' uses unknown primitive 'Aim'"));
}

HTN_TEST(Condition_ConstraintObject_AddsPrecondition) {
    DomainBuilder b("D");
    const htn::KeyId ready_key = b.key("ready");
    const auto ready = named(b, "Ready", [&](htn::ConditionListBuilder& c) { c.is(ready_key, yes()); });
    b.compound("Attack").method("Fire").condition(ready);
    HTN_CHECK(precondition(*htn_test::build(b), "attack.fire").equals(ready));
}

HTN_TEST(Condition_RegisteredName_ResolvesFromLibrary) {
    DomainBuilder b("D");
    const htn::KeyId has_a = b.key("HasA");
    const htn::KeyId has_b = b.key("HasB");
    const auto has_a_and_b =
        named(b, "Has A and B", [&](htn::ConditionListBuilder& c) { c.is(has_a, yes()).is(has_b, yes()); });
    b.add_constraint(has_a_and_b);
    b.compound("Get C").method("Direct").condition("Has A and B");
    HTN_CHECK(precondition(*htn_test::build(b), "get_c.direct").equals(has_a_and_b));
}

HTN_TEST(Condition_InlineDefinitionDeclaredLater_ResolvesByName) {
    DomainBuilder b("D");
    const htn::KeyId has_a = b.key("HasA");
    const htn::KeyId has_b = b.key("HasB");
    auto compound = b.compound("Get C");
    compound.method("Direct").condition("Has A and B");
    compound.method("Other").condition("Has A and B",
                                       [&](htn::ConditionListBuilder& c) { c.is(has_a, yes()).is(has_b, yes()); });
    HTN_CHECK(precondition(*htn_test::build(b), "get_c.direct").name() == "Has A and B");
}

HTN_TEST(Condition_UnknownName_ReportsProblem) {
    DomainBuilder b("D");
    b.compound("Get C").method("Direct").condition("Has A and B");
    HTN_CHECK(htn_test::reports(b, "Method 'get_c.direct' references unknown constraint 'Has A and B'"));
}

HTN_TEST(Condition_InlineDefinition_RegistersInDomainConstraints) {
    DomainBuilder b("D");
    const htn::KeyId ammo = b.key("Ammo");
    b.compound("Attack").method("Fire").condition(
        "Can Shoot", [&](htn::ConditionListBuilder& c) { c.greater(ammo, htn_test::num(0)); });
    HTN_CHECK(htn_test::build(b)->constraints().find("Can Shoot") >= 0);
}

HTN_TEST(Condition_TwoDifferentInlineDefinitionsSameName_ReportsProblem) {
    DomainBuilder b("D");
    const htn::KeyId ready = b.key("ready");
    auto compound = b.compound("Attack");
    compound.method("Fire").condition("Ready", [&](htn::ConditionListBuilder& c) { c.is(ready, yes()); });
    compound.method("Wait").condition("Ready", [&](htn::ConditionListBuilder& c) { c.is(ready, no()); });
    HTN_CHECK(htn_test::reports(b, "Two different constraints named 'Ready'"));
}

HTN_TEST(Condition_TwoEqualInlineDefinitionsSameName_KeepsOne) {
    DomainBuilder b("D");
    const htn::KeyId ready = b.key("ready");
    auto compound = b.compound("Attack");
    compound.method("Fire").condition("Ready", [&](htn::ConditionListBuilder& c) { c.is(ready, yes()); });
    compound.method("Wait").condition("Ready", [&](htn::ConditionListBuilder& c) { c.is(ready, yes()); });
    HTN_CHECK(htn_test::build(b)->constraints().size() == 1);
}

HTN_TEST(Invariant_InlineDefinition_AddsInvariant) {
    DomainBuilder b("D");
    const htn::KeyId dangerous = b.key("route_is_dangerous");
    b.compound("Route").method("Safe").invariant("Dangerous",
                                                 [&](htn::ConditionListBuilder& c) { c.is(dangerous, yes()); });
    HTN_CHECK(invariant(*htn_test::build(b), "route.safe").name() == "Dangerous");
}

HTN_TEST(Invariant_RegisteredName_ResolvesFromLibrary) {
    DomainBuilder b("D");
    const htn::KeyId key = b.key("route_is_dangerous");
    const auto dangerous = named(b, "Dangerous", [&](htn::ConditionListBuilder& c) { c.is(key, yes()); });
    b.add_constraint(dangerous);
    b.compound("Route").method("Safe").invariant("Dangerous");
    HTN_CHECK(invariant(*htn_test::build(b), "route.safe").equals(dangerous));
}
