// The built-in validation rules and the validator (#13, C# DomainValidatorTests).
// Validate_NullDomain is C#-only (a reference cannot be null).
#include <memory>
#include <string>
#include <vector>

#include "domain_support.hpp"
#include "htn/builder.hpp"
#include "htn/validation.hpp"
#include "test_framework.hpp"

using htn::DomainBuilder;
using htn::EffectType;
using htn::Severity;
using htn_test::codes;
using htn_test::num;
using htn_test::validate;
using htn_test::yes;

namespace {

using Strings = std::vector<std::string>;

bool contains(const Strings& list, const std::string& item) {
    return std::find(list.begin(), list.end(), item) != list.end();
}

std::unique_ptr<htn::Domain> safe_route(bool write_invariant) {
    DomainBuilder b("D");
    const htn::KeyId dangerous = b.key("route_is_dangerous");
    const htn::KeyId position = b.key("position");
    auto walk = b.compound("Route")
                    .method("Safe")
                    .invariant("Dangerous", [&](htn::ConditionListBuilder& c) { c.is(dangerous, yes()); })
                    .action("Walk");
    walk.do_action("demo.walk");
    walk.effect("Move", EffectType::PlanAndExecute,
                [&](htn::EffectListBuilder& e) { e.set(write_invariant ? dangerous : position, num(1)); });
    return htn_test::build(b);
}

enum class Guard { None, HasAmmo, Always };

// A guard constraint over the builder's symbols: `Ammo > 0`, or one with no condition.
htn::Constraint guard(DomainBuilder& b, Guard kind) {
    const htn::KeyId ammo = b.key("Ammo");
    return kind == Guard::HasAmmo
               ? htn_test::named(b, "Has Ammo", [&](htn::ConditionListBuilder& c) { c.greater(ammo, num(0)); })
               : htn_test::named(b, "Always", [](htn::ConditionListBuilder&) {});
}

// attack.fire [method condition] -> aim [aim condition], shoot, attack.
std::unique_ptr<htn::Domain> attack(Guard method_condition, Guard aim_condition) {
    DomainBuilder b("D");
    auto fire = b.compound("Attack").method("Fire");
    if (method_condition != Guard::None) {
        fire.condition(guard(b, method_condition));
    }
    auto aim = fire.action("Aim").do_action("demo.aim");
    if (aim_condition != Guard::None) {
        aim.condition(guard(b, aim_condition));
    }
    fire.action("Shoot").do_action("demo.shoot").end().call("Attack");
    return htn_test::build(b);
}

std::unique_ptr<htn::Domain> mutual_loop() {
    DomainBuilder b("D");
    b.compound("Loop B").method("Go").call("Loop A");
    b.compound("Loop A").method("Go").call("Loop B");
    return htn_test::build(b);
}

class FixedRule final : public htn::ValidationRule {
public:
    void check(const htn::Domain& domain, std::vector<htn::ValidationIssue>& issues) const override {
        issues.push_back(htn::ValidationIssue{Severity::Error, "custom", htn::ValidationElementKind::Domain,
                                              domain.id(), "Custom finding."});
    }
};

}  // namespace

HTN_TEST(Validate_ValidDomainAllActionsRegistered_ReturnsEmptyReport) {
    DomainBuilder b("D");
    const htn::KeyId ammo = b.key("Ammo");
    b.compound("Attack")
        .method("Fire")
        .condition("Can Shoot", [&](htn::ConditionListBuilder& c) { c.greater(ammo, num(0)); })
        .action("Shoot")
        .do_action("demo.shoot");
    HTN_CHECK(validate(*htn_test::build(b), {"demo.shoot"}).issues().empty());
}

HTN_TEST(Validate_PrimitiveWithoutAction_ReportsError) {
    DomainBuilder b("D");
    b.compound("Attack").method("Fire").action("Shoot");
    HTN_CHECK(codes(validate(*htn_test::build(b))) == Strings{"Error primitive-without-action shoot"});
}

HTN_TEST(Validate_UnregisteredActionWithCatalog_ReportsError) {
    DomainBuilder b("D");
    b.compound("Attack").method("Fire").action("Shoot").do_action("demo.shoot");
    HTN_CHECK(codes(validate(*htn_test::build(b), {"demo.other"})) == Strings{"Error unregistered-action shoot"});
}

HTN_TEST(Validate_UnregisteredActionWithoutCatalog_ReportsNothing) {
    DomainBuilder b("D");
    b.compound("Attack").method("Fire").action("Shoot").do_action("demo.shoot");
    HTN_CHECK(htn::DomainValidator().validate(*htn_test::build(b)).issues().empty());
}

HTN_TEST(Validate_MethodPrefixDiffersFromCompound_ReportsWarning) {
    DomainBuilder b("D");
    b.compound("Combat").method("Reload", "attack.reload").action("Reload").do_action("demo.reload");
    const auto report = validate(*htn_test::build(b), {"demo.reload"});
    HTN_CHECK(report.issues().size() == 1
              && report.issues()[0].message
                     == "Method 'attack.reload' belongs to compound 'combat' but its ID prefix is 'attack'.");
}

HTN_TEST(Validate_QualifiedMethodMatchingQualifiedCompound_ReportsNothing) {
    DomainBuilder combat("Combat");
    combat.compound("Attack").method("Fire").action("Shoot").do_action("demo.shoot");
    const auto included = htn_test::build(combat);
    DomainBuilder host("Host");
    host.include(*included);
    HTN_CHECK(validate(*htn_test::build(host), {"demo.shoot"}).issues().empty());
}

HTN_TEST(Validate_SameKeyInPreconditionAndInvariant_ReportsWarning) {
    DomainBuilder b("D");
    const htn::KeyId danger = b.key("danger");
    b.compound("Route")
        .method("Safe")
        .condition("Danger seen", [&](htn::ConditionListBuilder& c) { c.is(danger, yes()); })
        .invariant("Danger stays", [&](htn::ConditionListBuilder& c) { c.is(danger, yes()); })
        .action("Walk")
        .do_action("demo.walk");
    HTN_CHECK(codes(validate(*htn_test::build(b), {"demo.walk"}))
              == Strings{"Warning precondition-invariant-same-key route.safe"});
}

HTN_TEST(Validate_TwoSharedKeys_ReportsOneWarningPerKey) {
    DomainBuilder b("D");
    const htn::KeyId a = b.key("a");
    const htn::KeyId bk = b.key("b");
    b.compound("Route")
        .method("Safe")
        .condition("Seen", [&](htn::ConditionListBuilder& c) { c.is(a, yes()).is(bk, yes()); })
        .invariant("Stays", [&](htn::ConditionListBuilder& c) { c.is(bk, yes()).is(a, yes()); })
        .action("Walk")
        .do_action("demo.walk");
    HTN_CHECK(validate(*htn_test::build(b), {"demo.walk"}).count(Severity::Warning) == 2);
}

HTN_TEST(Validate_MethodWithoutSubtasks_ReportsInfo) {
    DomainBuilder b("D");
    const htn::KeyId has_key = b.key("has_key");
    b.compound("Ensure Has Key").method("Already Has Key").condition("Has Key", [&](htn::ConditionListBuilder& c) {
        c.is(has_key, yes());
    });
    HTN_CHECK(codes(validate(*htn_test::build(b)))
              == Strings{"Info method-without-subtasks ensure_has_key.already_has_key"});
}

HTN_TEST(Validate_InvariantWrittenByDirectSubtask_ReportsWarning) {
    HTN_CHECK(
        contains(codes(validate(*safe_route(true), {"demo.walk"})), "Warning invariant-written-in-subtree route.safe"));
}

HTN_TEST(Validate_InvariantWrittenThroughNestedCompound_ReportsWarning) {
    DomainBuilder b("D");
    const htn::KeyId dangerous = b.key("route_is_dangerous");
    b.compound("Route")
        .method("Safe")
        .invariant("Dangerous", [&](htn::ConditionListBuilder& c) { c.is(dangerous, yes()); })
        .call("Cross");
    b.compound("Cross")
        .method("Jump")
        .action("Jump")
        .do_action("demo.jump")
        .effect("Clear danger", EffectType::PlanAndExecute,
                [&](htn::EffectListBuilder& e) { e.set(dangerous, htn::Value::from_bool(false)); });
    HTN_CHECK(contains(codes(validate(*htn_test::build(b), {"demo.jump"})),
                       "Warning invariant-written-in-subtree route.safe"));
}

HTN_TEST(Validate_InvariantWrittenByPlanOnlyEffect_ReportsWarning) {
    DomainBuilder b("D");
    const htn::KeyId dangerous = b.key("route_is_dangerous");
    b.compound("Route")
        .method("Safe")
        .invariant("Dangerous", [&](htn::ConditionListBuilder& c) { c.is(dangerous, yes()); })
        .action("Walk")
        .do_action("demo.walk")
        .effect("Predict", EffectType::PlanOnly,
                [&](htn::EffectListBuilder& e) { e.set(dangerous, htn::Value::from_bool(false)); });
    HTN_CHECK(contains(codes(validate(*htn_test::build(b), {"demo.walk"})),
                       "Warning invariant-written-in-subtree route.safe"));
}

HTN_TEST(Validate_InvariantNotWrittenInSubtree_ReportsNothing) {
    HTN_CHECK(validate(*safe_route(false), {"demo.walk"}).issues().empty());
}

HTN_TEST(Validate_InvariantWrittenInSubtree_MessageNamesPrimitive) {
    const auto report = validate(*safe_route(true), {"demo.walk"});
    HTN_CHECK(report.issues().size() == 1
              && report.issues()[0].message
                     == "Invariant key 'route_is_dangerous' of method 'route.safe' is written by primitive 'walk' in "
                        "the method's own subtree; the method would invalidate itself.");
}

HTN_TEST(Validate_RecursiveSubtreeForInvariant_Terminates) {
    DomainBuilder b("D");
    const htn::KeyId awake = b.key("awake");
    b.compound("Patrol")
        .method("Loop")
        .invariant("Awake", [&](htn::ConditionListBuilder& c) { c.is(awake, yes()); })
        .action("Walk")
        .do_action("demo.walk")
        .end()
        .call("Patrol");
    HTN_CHECK(validate(*htn_test::build(b), {"demo.walk"}).issues().empty());
}

HTN_TEST(Validate_SelfRecursionWithoutConditions_ReportsWarning) {
    HTN_CHECK(codes(validate(*attack(Guard::None, Guard::None), {"demo.aim", "demo.shoot"}))
              == Strings{"Warning unguarded-recursion attack"});
}

HTN_TEST(Validate_SelfRecursionWithMethodPrecondition_ReportsNothing) {
    HTN_CHECK(validate(*attack(Guard::HasAmmo, Guard::None), {"demo.aim", "demo.shoot"}).issues().empty());
}

HTN_TEST(Validate_SelfRecursionAfterPrimitiveWithPrecondition_ReportsNothing) {
    HTN_CHECK(validate(*attack(Guard::None, Guard::HasAmmo), {"demo.aim", "demo.shoot"}).issues().empty());
}

HTN_TEST(Validate_SelfRecursionWithEmptyConstraint_ReportsWarning) {
    HTN_CHECK(codes(validate(*attack(Guard::Always, Guard::None), {"demo.aim", "demo.shoot"}))
              == Strings{"Warning unguarded-recursion attack"});
}

HTN_TEST(Validate_MutualRecursionWithoutConditions_ReportsOneWarning) {
    HTN_CHECK(validate(*mutual_loop()).count(Severity::Warning) == 1);
}

HTN_TEST(Validate_MutualRecursion_ElementIsSmallestCompoundId) {
    const auto report = validate(*mutual_loop());
    HTN_CHECK(report.issues().size() == 1 && report.issues()[0].element_id == "loop_a"
              && report.issues()[0].message
                     == "Recursion through loop_a -> loop_b has no condition on its path; planning can only stop at the "
                        "depth limit.");
}

HTN_TEST(Validate_AdditionalRule_RunsAfterBuiltInRules) {
    DomainBuilder b("D");
    b.compound("Attack").method("Fire").action("Shoot");
    const htn::DomainValidator validator(nullptr, {std::make_shared<FixedRule>()});
    const auto report = validator.validate(*htn_test::build(b));
    HTN_CHECK(report.issues().size() == 2 && report.issues()[0].code == "primitive-without-action"
              && report.issues()[1].code == "custom");
}

HTN_TEST(Validate_SameDomainTwice_ProducesIdenticalText) {
    const auto domain = mutual_loop();
    HTN_CHECK(validate(*domain).to_string() == validate(*domain).to_string());
}
