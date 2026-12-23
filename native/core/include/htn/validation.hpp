// Domain validation (C# DomainValidator, ValidationReport, ValidationIssue and the built-in rules,
// #13 and #59): what a well-formed domain can still get wrong, in one report ordered by severity.
#pragma once

#include <cstdint>
#include <memory>
#include <string>
#include <string_view>
#include <unordered_set>
#include <vector>

#include "htn/api.hpp"
#include "htn/domain.hpp"
#include "htn/status.hpp"

namespace htn {

/** Severity of an issue, most severe first. Values equal the C ABI's HTN_SEVERITY_* codes and C# ValidationSeverity. */
enum class Severity : int32_t {
    Error = 0,
    Warning = 1,
    Info = 2,
};

/** Kind of element an issue points at. Values equal the C ABI's HTN_VALIDATION_* codes and C# ValidationElementKind. */
enum class ValidationElementKind : int32_t {
    Domain = 0,
    Compound = 1,
    Method = 2,
    Primitive = 3,
    Constraint = 4,
    EffectSet = 5,
};

/** Stable codes of the built-in rules (C# ValidationCodes). */
struct ValidationCodes {
    static constexpr std::string_view PrimitiveWithoutAction = "primitive-without-action";
    static constexpr std::string_view UnregisteredAction = "unregistered-action";
    static constexpr std::string_view InvariantWrittenInSubtree = "invariant-written-in-subtree";
    static constexpr std::string_view UnguardedRecursion = "unguarded-recursion";
    static constexpr std::string_view MethodIdPrefixMismatch = "method-id-prefix-mismatch";
    static constexpr std::string_view PreconditionInvariantSameKey = "precondition-invariant-same-key";
    static constexpr std::string_view MethodWithoutSubtasks = "method-without-subtasks";
    static constexpr std::string_view OpaqueLogic = "opaque-logic";
};

/** "Error", "Warning" or "Info". */
HTN_CORE_API std::string_view to_string(Severity severity);

/** "Domain", "Compound", "Method", "Primitive", "Constraint" or "EffectSet". */
HTN_CORE_API std::string_view to_string(ValidationElementKind kind);

/** One finding, pointing at one element by kind and ID (for a constraint or effect set, its name). */
struct HTN_CORE_API ValidationIssue {
    Severity severity = Severity::Error;
    std::string code;
    ValidationElementKind element_kind = ValidationElementKind::Domain;
    std::string element_id;
    std::string message;

    /**
     * An issue (C# `new ValidationIssue(...)`): Argument (`Value must not be blank`, ArgumentKind Code,
     * ElementId or Message) when the code, element ID or message is blank.
     */
    static Status make(Severity severity, std::string_view code, ValidationElementKind element_kind,
                       std::string_view element_id, std::string_view message, ValidationIssue& out, ErrorInfo& error);

    /** "Warning [method-id-prefix-mismatch] Method attack.fire: message". */
    std::string to_string() const;
};

/** Immutable list of issues: errors, then warnings, then infos, keeping the given order within a severity. */
class HTN_CORE_API ValidationReport {
public:
    /** A report with no issue. */
    ValidationReport() = default;

    /** A report of `issues`, ordered by severity (stable). */
    explicit ValidationReport(std::vector<ValidationIssue> issues);

    /** The issues, errors first. */
    const std::vector<ValidationIssue>& issues() const { return issues_; }

    /** Whether there is at least one error. */
    bool has_errors() const { return count(Severity::Error) > 0; }

    /** True when there is no error. */
    bool is_valid() const { return !has_errors(); }

    /** Number of issues with the severity. */
    int32_t count(Severity severity) const;

    /** The issues pointing at one element (ordinal ID), in report order. */
    std::vector<ValidationIssue> issues_for(ValidationElementKind kind, std::string_view element_id) const;

    /** A report with the issues of both, this report's first within each severity. */
    ValidationReport merge(const ValidationReport& other) const;

    /** One issue per line; "No issues." when empty. */
    std::string to_string() const;

private:
    std::vector<ValidationIssue> issues_;
};

/** Answers whether an action ID is registered (C# IActionIdCatalog); the engine's action registry. */
class ActionIdCatalog {
public:
    virtual ~ActionIdCatalog() = default;

    /** Whether an action with this ID is registered. */
    virtual bool contains(std::string_view action_id) const = 0;
};

/** A catalog holding a list of registered action IDs (ordinal). */
class ActionIdSet final : public ActionIdCatalog {
public:
    ActionIdSet() = default;

    /** Adds an action ID. */
    void add(std::string_view action_id) { ids_.emplace(action_id); }

    bool contains(std::string_view action_id) const override { return ids_.count(std::string(action_id)) != 0; }

private:
    std::unordered_set<std::string> ids_;
};

/** One validation rule over a built domain (C# IDomainValidationRule). */
class ValidationRule {
public:
    virtual ~ValidationRule() = default;

    /** Appends the issues the rule finds, in a deterministic order. */
    virtual void check(const Domain& domain, std::vector<ValidationIssue>& issues) const = 0;
};

/**
 * Runs the built-in rules, then the additional ones in order (#13 rules 33 to 39a and 42): primitive
 * without action, unregistered action (only with a catalog), method ID prefix, precondition and
 * invariant on one key, method without subtasks, invariant written in the subtree, unguarded
 * recursion, opaque logic. Never fails for domain content; stateless and reusable.
 */
class HTN_CORE_API DomainValidator {
public:
    /** A validator; without a catalog the unregistered-action rule is skipped. The catalog must outlive it. */
    explicit DomainValidator(const ActionIdCatalog* catalog = nullptr,
                             std::vector<std::shared_ptr<const ValidationRule>> additional_rules = {});

    /** Validates the domain. */
    ValidationReport validate(const Domain& domain) const;

private:
    const ActionIdCatalog* catalog_;
    std::vector<std::shared_ptr<const ValidationRule>> additional_rules_;
};

}  // namespace htn
