// The opaque-logic rule (#59, domain rule 39a, C# OpaqueLogicRuleTests), and free logic as a recursion guard.
#include <memory>
#include <string>
#include <vector>

#include "domain_support.hpp"
#include "htn/validation.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"

using htn::EffectType;
using htn::Severity;
using htn::ValidationElementKind;
using htn_test::Graph;

namespace {

// work.go [constraint] -> step [effect set], each optional (-1 for none).
std::vector<htn::ValidationIssue> opaque(Graph& g, int32_t constraint, int32_t effect_set) {
    const int32_t step = g.primitive("step", "step", "test.step", {},
                                     effect_set < 0 ? std::vector<int32_t>{} : std::vector<int32_t>{effect_set});
    const int32_t work = g.compound("work", "work");
    g.attach(work, g.method("work.go", "go", constraint < 0 ? std::vector<int32_t>{} : std::vector<int32_t>{constraint},
                            {Graph::p(step)}));
    const auto domain = g.domain("d", "d", {work});
    std::vector<htn::ValidationIssue> found;
    const htn::ValidationReport report = htn::DomainValidator().validate(*domain);
    for (const htn::ValidationIssue& issue : report.issues()) {
        if (issue.code == htn::ValidationCodes::OpaqueLogic) {
            found.push_back(issue);
        }
    }
    return found;
}

int32_t custom_constraint(Graph& g, const char* file = "", int32_t line = 0) {
    return g.constraint(htn_test::custom("C", std::make_shared<htn_test::FixedCheck>(1), file, line));
}

int32_t custom_effect_set(Graph& g) {
    return g.effect_set(htn_test::custom("E", EffectType::PlanOnly, std::make_shared<htn_test::SetsTrue>(g.key("x"))));
}

}  // namespace

HTN_TEST(Validate_CustomConstraint_ReportsOpaqueInfo) {
    Graph g;
    const auto issues = opaque(g, custom_constraint(g), -1);
    HTN_CHECK(issues.size() == 1 && issues[0].element_kind == ValidationElementKind::Constraint
              && issues[0].severity == Severity::Info);
}

HTN_TEST(Validate_CustomEffectSet_ReportsOpaqueInfo) {
    Graph g;
    const auto issues = opaque(g, -1, custom_effect_set(g));
    HTN_CHECK(issues.size() == 1 && issues[0].element_kind == ValidationElementKind::EffectSet);
}

HTN_TEST(Validate_OpaqueInfo_MessageNamesOrigin) {
    Graph g;
    const auto issues = opaque(g, custom_constraint(g, "/x/Domain.cs", 7), -1);
    HTN_CHECK(issues.size() == 1
              && issues[0].message
                     == "Constraint 'C' is free logic (lambda at Domain.cs:7); its conditions are opaque to the graph, "
                        "HDDL export and learning features.");
}

HTN_TEST(Validate_ConstraintsBeforeEffectSets_KeepsLibraryOrder) {
    Graph g;
    const int32_t constraint = custom_constraint(g);
    const auto issues = opaque(g, constraint, custom_effect_set(g));
    HTN_CHECK(issues.size() == 2 && issues[0].element_id == "C" && issues[1].element_id == "E");
}

HTN_TEST(Validate_DataOnlyDomain_ReportsNoOpaqueInfo) {
    Graph g;
    const htn::KeyId x = g.key("x");
    const int32_t data = g.named("D", [&](htn::ConditionListBuilder& c) { c.is(x, htn_test::num(1)); });
    HTN_CHECK(opaque(g, data, -1).empty());
}

HTN_TEST(Validate_RecursionGuardedByCustom_ReportsNoUnguardedRecursion) {
    Graph g;
    const int32_t more = g.constraint(htn_test::custom("More", std::make_shared<htn_test::FixedCheck>(0)));
    const int32_t step = g.primitive("step", "step", "test.step");
    const int32_t loop = g.compound("loop", "loop");
    g.attach(loop, g.method("loop.again", "again", {more}, {Graph::p(step), Graph::c(loop)}));
    const auto report = htn::DomainValidator().validate(*g.domain("d", "d", {loop}));
    bool unguarded = false;
    for (const htn::ValidationIssue& issue : report.issues()) {
        unguarded = unguarded || issue.code == htn::ValidationCodes::UnguardedRecursion;
    }
    HTN_CHECK(!unguarded);
}

HTN_TEST(Validate_CustomEffectSet_MessageNamesTheInvariantCheck) {
    Graph g;
    const auto issues = opaque(g, -1, custom_effect_set(g));
    HTN_CHECK(issues.size() == 1
              && issues[0].message
                     == "Effect set 'E' is free logic (lambda (source unknown)); its effects are opaque to the graph, "
                        "HDDL export, learning features and the invariant check.");
}
