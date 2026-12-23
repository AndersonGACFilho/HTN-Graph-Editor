// A single validation issue (#13, C# ValidationIssueTests).
#include <string>

#include "htn/validation.hpp"
#include "test_framework.hpp"

using htn::Severity;
using htn::ValidationElementKind;
using htn::ValidationIssue;

HTN_TEST(Constructor_BlankCode_ThrowsArgumentException) {
    ValidationIssue issue;
    htn::ErrorInfo error;
    HTN_CHECK(ValidationIssue::make(Severity::Error, " ", ValidationElementKind::Domain, "d", "m", issue, error)
                  == htn::Status::Argument
              && error.argument == htn::ArgumentKind::Code && error.message == "Value must not be blank");
}

HTN_TEST(ToString_Warning_StartsWithSeverityAndCode) {
    ValidationIssue issue;
    htn::ErrorInfo error;
    ValidationIssue::make(Severity::Warning, htn::ValidationCodes::MethodIdPrefixMismatch,
                          ValidationElementKind::Method, "attack.fire", "message", issue, error);
    HTN_CHECK(issue.to_string() == "Warning [method-id-prefix-mismatch] Method attack.fire: message");
}
