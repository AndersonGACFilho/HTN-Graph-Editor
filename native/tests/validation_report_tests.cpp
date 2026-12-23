// The validation report (#13 rule 43, C# ValidationReportTests): ordering, counts, lookup and merge.
#include <string>
#include <vector>

#include "htn/validation.hpp"
#include "test_framework.hpp"

using htn::Severity;
using htn::ValidationElementKind;
using htn::ValidationIssue;
using htn::ValidationReport;

namespace {

ValidationIssue issue(Severity severity, const char* code) {
    return ValidationIssue{severity, code, ValidationElementKind::Domain, "d", "message"};
}

std::vector<std::string> codes(const ValidationReport& report) {
    std::vector<std::string> out;
    for (const ValidationIssue& i : report.issues()) {
        out.push_back(i.code);
    }
    return out;
}

}  // namespace

HTN_TEST(Constructor_MixedSeverities_OrdersErrorsFirst) {
    const ValidationReport report(
        {issue(Severity::Info, "i"), issue(Severity::Warning, "w"), issue(Severity::Error, "e")});
    HTN_CHECK(codes(report) == (std::vector<std::string>{"e", "w", "i"}));
}

HTN_TEST(Constructor_SameSeverity_KeepsGivenOrder) {
    const ValidationReport report({issue(Severity::Warning, "b"), issue(Severity::Warning, "a")});
    HTN_CHECK(codes(report) == (std::vector<std::string>{"b", "a"}));
}

HTN_TEST(HasErrors_OnlyWarnings_IsFalse) { HTN_CHECK(!ValidationReport({issue(Severity::Warning, "w")}).has_errors()); }

HTN_TEST(IsValid_OnlyInfos_IsTrue) { HTN_CHECK(ValidationReport({issue(Severity::Info, "i")}).is_valid()); }

HTN_TEST(Count_Warnings_CountsOnlyWarnings) {
    const ValidationReport report(
        {issue(Severity::Warning, "w"), issue(Severity::Error, "e"), issue(Severity::Warning, "x")});
    HTN_CHECK(report.count(Severity::Warning) == 2);
}

HTN_TEST(For_ElementKindAndId_ReturnsMatchingIssues) {
    const ValidationReport report({
        ValidationIssue{Severity::Warning, "a", ValidationElementKind::Method, "attack.fire", "m"},
        ValidationIssue{Severity::Warning, "b", ValidationElementKind::Compound, "attack.fire", "m"},
    });
    const auto found = report.issues_for(ValidationElementKind::Method, "attack.fire");
    HTN_CHECK(found.size() == 1 && found[0].code == "a");
}

HTN_TEST(Merge_TwoReports_KeepsThisReportFirstWithinSeverity) {
    const ValidationReport first({issue(Severity::Warning, "first")});
    const ValidationReport second({issue(Severity::Warning, "second"), issue(Severity::Error, "error")});
    HTN_CHECK(codes(first.merge(second)) == (std::vector<std::string>{"error", "first", "second"}));
}

HTN_TEST(ToString_Empty_IsNoIssues) { HTN_CHECK(ValidationReport().to_string() == "No issues."); }

HTN_TEST(Empty_Issues_IsEmpty) { HTN_CHECK(ValidationReport().issues().empty()); }
