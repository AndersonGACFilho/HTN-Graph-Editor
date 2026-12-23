#include "htn/validation.hpp"

#include <algorithm>
#include <unordered_set>
#include <utility>

#include "htn/text.hpp"

namespace htn {
namespace {

std::string quoted(std::string_view text) { return std::string("'").append(text).append("'"); }

void add(std::vector<ValidationIssue>& issues, Severity severity, std::string_view code, ValidationElementKind kind,
         std::string_view id, std::string message) {
    issues.push_back(ValidationIssue{severity, std::string(code), kind, std::string(id), std::move(message)});
}

void primitive_without_action(const Domain& domain, std::vector<ValidationIssue>& issues) {
    for (const PrimitiveTask& primitive : domain.primitives()) {
        if (!primitive.has_action) {
            add(issues, Severity::Error, ValidationCodes::PrimitiveWithoutAction, ValidationElementKind::Primitive,
                primitive.id, "Primitive " + quoted(primitive.id) + " has no action.");
        }
    }
}

void unregistered_action(const Domain& domain, const ActionIdCatalog& catalog, std::vector<ValidationIssue>& issues) {
    for (const PrimitiveTask& primitive : domain.primitives()) {
        if (primitive.has_action && !catalog.contains(primitive.action_id)) {
            add(issues, Severity::Error, ValidationCodes::UnregisteredAction, ValidationElementKind::Primitive,
                primitive.id,
                "Primitive " + quoted(primitive.id) + " uses action " + quoted(primitive.action_id)
                    + ", which is not registered.");
        }
    }
}

void method_id_prefix(const Domain& domain, std::vector<ValidationIssue>& issues) {
    for (const Method& method : domain.methods()) {
        const std::string prefix = method.id.substr(0, method.id.rfind('.'));
        const std::string& owner = domain.compound(method.compound).id;
        if (prefix != owner) {
            add(issues, Severity::Warning, ValidationCodes::MethodIdPrefixMismatch, ValidationElementKind::Method,
                method.id,
                "Method " + quoted(method.id) + " belongs to compound " + quoted(owner) + " but its ID prefix is "
                    + quoted(prefix) + ".");
        }
    }
}

void precondition_invariant_same_key(const Domain& domain, std::vector<ValidationIssue>& issues) {
    for (const Method& method : domain.methods()) {
        std::unordered_set<KeyId> invariant_keys;
        for (const ConstraintId id : method.invariants) {
            for (const Condition& condition : domain.constraints().at(id).conditions()) {
                invariant_keys.insert(condition.key);
            }
        }
        std::unordered_set<KeyId> reported;
        for (const ConstraintId id : method.preconditions) {
            for (const Condition& condition : domain.constraints().at(id).conditions()) {
                if (invariant_keys.count(condition.key) != 0 && reported.insert(condition.key).second) {
                    add(issues, Severity::Warning, ValidationCodes::PreconditionInvariantSameKey,
                        ValidationElementKind::Method, method.id,
                        "Method " + quoted(method.id) + " tests key "
                            + quoted(domain.symbols().keys.text(condition.key))
                            + " in a precondition and in an invariant; both are evaluated (the spec keeps only the "
                              "invariant).");
                }
            }
        }
    }
}

void method_without_subtasks(const Domain& domain, std::vector<ValidationIssue>& issues) {
    for (const Method& method : domain.methods()) {
        if (method.subtasks.empty()) {
            add(issues, Severity::Info, ValidationCodes::MethodWithoutSubtasks, ValidationElementKind::Method,
                method.id,
                "Method " + quoted(method.id)
                    + " has no subtasks (intentional for an already-satisfied case such as already_has_key).");
        }
    }
}

// Every primitive reachable from a method's subtasks, depth first in port order, each compound once.
void visit(const Domain& domain, const Method& method, std::vector<int32_t>& primitives,
           std::vector<bool>& seen_primitives, std::vector<bool>& visited_compounds) {
    for (const TaskRef& subtask : method.subtasks) {
        const auto index = static_cast<std::size_t>(subtask.index);
        if (subtask.kind == TaskKind::Primitive) {
            if (!seen_primitives[index]) {
                seen_primitives[index] = true;
                primitives.push_back(subtask.index);
            }
        } else if (!visited_compounds[index]) {
            visited_compounds[index] = true;
            for (const int32_t inner : domain.compound(subtask.index).methods) {
                visit(domain, domain.method(inner), primitives, seen_primitives, visited_compounds);
            }
        }
    }
}

bool writes(const Domain& domain, const PrimitiveTask& primitive, KeyId key) {
    for (const EffectSetId id : primitive.effect_sets) {
        for (const Effect& effect : domain.effect_sets().at(id).effects()) {
            if (effect.key == key) {
                return true;
            }
        }
    }
    return false;
}

void invariant_written_in_subtree(const Domain& domain, std::vector<ValidationIssue>& issues) {
    for (const Method& method : domain.methods()) {
        if (method.invariants.empty()) {
            continue;
        }
        std::vector<int32_t> subtree;
        std::vector<bool> seen_primitives(domain.primitives().size(), false);
        std::vector<bool> visited_compounds(domain.compounds().size(), false);
        visit(domain, method, subtree, seen_primitives, visited_compounds);
        std::unordered_set<KeyId> reported;
        for (const ConstraintId id : method.invariants) {
            for (const Condition& condition : domain.constraints().at(id).conditions()) {
                if (!reported.insert(condition.key).second) {
                    continue;
                }
                const auto writer = std::find_if(subtree.begin(), subtree.end(), [&](int32_t primitive) {
                    return writes(domain, domain.primitive(primitive), condition.key);
                });
                if (writer != subtree.end()) {
                    add(issues, Severity::Warning, ValidationCodes::InvariantWrittenInSubtree,
                        ValidationElementKind::Method, method.id,
                        "Invariant key " + quoted(domain.symbols().keys.text(condition.key)) + " of method "
                            + quoted(method.id) + " is written by primitive " + quoted(domain.primitive(*writer).id)
                            + " in the method's own subtree; the method would invalidate itself.");
                }
            }
        }
    }
}

bool guards(const Constraint& constraint) { return !constraint.conditions().empty() || constraint.is_opaque(); }

// Strongly connected components (Tarjan), iteratively; membership does not depend on the visit order.
std::vector<std::vector<int32_t>> components(const std::vector<std::vector<int32_t>>& edges) {
    struct Frame {
        int32_t node;
        std::size_t edge;
    };
    const std::size_t count = edges.size();
    std::vector<int32_t> index(count, -1);
    std::vector<int32_t> low(count, 0);
    std::vector<bool> on_stack(count, false);
    std::vector<int32_t> stack;
    std::vector<std::vector<int32_t>> found;
    int32_t next = 0;
    const auto open = [&](int32_t node, std::vector<Frame>& calls) {
        index[static_cast<std::size_t>(node)] = next;
        low[static_cast<std::size_t>(node)] = next;
        ++next;
        stack.push_back(node);
        on_stack[static_cast<std::size_t>(node)] = true;
        calls.push_back(Frame{node, 0});
    };
    for (std::size_t start = 0; start < count; ++start) {
        if (index[start] >= 0) {
            continue;
        }
        std::vector<Frame> calls;
        open(static_cast<int32_t>(start), calls);
        while (!calls.empty()) {
            const auto v = static_cast<std::size_t>(calls.back().node);
            if (calls.back().edge < edges[v].size()) {
                const int32_t w = edges[v][calls.back().edge++];
                const auto wi = static_cast<std::size_t>(w);
                if (index[wi] < 0) {
                    open(w, calls);
                } else if (on_stack[wi]) {
                    low[v] = std::min(low[v], index[wi]);
                }
                continue;
            }
            if (low[v] == index[v]) {
                std::vector<int32_t> component;
                int32_t member = -1;
                do {
                    member = stack.back();
                    stack.pop_back();
                    on_stack[static_cast<std::size_t>(member)] = false;
                    component.push_back(member);
                } while (member != static_cast<int32_t>(v));
                found.push_back(std::move(component));
            }
            calls.pop_back();
            if (!calls.empty()) {
                const auto u = static_cast<std::size_t>(calls.back().node);
                low[u] = std::min(low[u], low[v]);
            }
        }
    }
    return found;
}

void unguarded_recursion(const Domain& domain, std::vector<ValidationIssue>& issues) {
    std::vector<std::vector<int32_t>> edges(domain.compounds().size());
    for (std::size_t c = 0; c < domain.compounds().size(); ++c) {
        for (const int32_t m : domain.compounds()[c].methods) {
            const Method& method = domain.method(m);
            bool guarded = false;
            for (const ConstraintId id : method.preconditions) {
                guarded = guarded || guards(domain.constraints().at(id));
            }
            for (const ConstraintId id : method.invariants) {
                guarded = guarded || guards(domain.constraints().at(id));
            }
            for (std::size_t i = 0; i < method.subtasks.size() && !guarded; ++i) {
                const TaskRef& subtask = method.subtasks[i];
                if (subtask.kind == TaskKind::Compound) {
                    if (std::find(edges[c].begin(), edges[c].end(), subtask.index) == edges[c].end()) {
                        edges[c].push_back(subtask.index);
                    }
                    continue;
                }
                for (const ConstraintId id : domain.primitive(subtask.index).preconditions) {
                    guarded = guarded || guards(domain.constraints().at(id));
                }
            }
        }
    }
    std::vector<std::vector<std::string>> recursions;
    for (const std::vector<int32_t>& component : components(edges)) {
        const auto first = static_cast<std::size_t>(component[0]);
        if (component.size() < 2
            && std::find(edges[first].begin(), edges[first].end(), component[0]) == edges[first].end()) {
            continue;
        }
        std::vector<std::string> ids;
        for (const int32_t compound : component) {
            ids.push_back(domain.compound(compound).id);
        }
        std::sort(ids.begin(), ids.end());
        recursions.push_back(std::move(ids));
    }
    std::stable_sort(recursions.begin(), recursions.end(),
                     [](const std::vector<std::string>& a, const std::vector<std::string>& b) { return a[0] < b[0]; });
    for (const std::vector<std::string>& ids : recursions) {
        std::string path;
        for (std::size_t i = 0; i < ids.size(); ++i) {
            path.append(i > 0 ? " -> " : "").append(ids[i]);
        }
        add(issues, Severity::Warning, ValidationCodes::UnguardedRecursion, ValidationElementKind::Compound, ids[0],
            "Recursion through " + path + " has no condition on its path; planning can only stop at the depth limit.");
    }
}

void opaque_logic(const Domain& domain, std::vector<ValidationIssue>& issues) {
    for (ConstraintId id = 0; id < domain.constraints().size(); ++id) {
        const Constraint& constraint = domain.constraints().at(id);
        if (constraint.is_opaque()) {
            std::string origin;
            constraint.origin().append_text(origin);
            add(issues, Severity::Info, ValidationCodes::OpaqueLogic, ValidationElementKind::Constraint,
                constraint.name(),
                "Constraint " + quoted(constraint.name()) + " is free logic (" + origin
                    + "); its conditions are opaque to the graph, HDDL export and learning features.");
        }
    }
    for (EffectSetId id = 0; id < domain.effect_sets().size(); ++id) {
        const EffectSet& effect_set = domain.effect_sets().at(id);
        if (effect_set.is_opaque()) {
            std::string origin;
            effect_set.origin().append_text(origin);
            add(issues, Severity::Info, ValidationCodes::OpaqueLogic, ValidationElementKind::EffectSet,
                effect_set.name(),
                "Effect set " + quoted(effect_set.name()) + " is free logic (" + origin
                    + "); its effects are opaque to the graph, HDDL export, learning features and the invariant "
                      "check.");
        }
    }
}

}  // namespace

std::string_view to_string(Severity severity) {
    switch (severity) {
        case Severity::Error: return "Error";
        case Severity::Warning: return "Warning";
        default: return "Info";
    }
}

std::string_view to_string(ValidationElementKind kind) {
    switch (kind) {
        case ValidationElementKind::Domain: return "Domain";
        case ValidationElementKind::Compound: return "Compound";
        case ValidationElementKind::Method: return "Method";
        case ValidationElementKind::Primitive: return "Primitive";
        case ValidationElementKind::Constraint: return "Constraint";
        default: return "EffectSet";
    }
}

Status ValidationIssue::make(Severity severity, std::string_view code, ValidationElementKind element_kind,
                             std::string_view element_id, std::string_view message, ValidationIssue& out,
                             ErrorInfo& error) {
    const std::pair<std::string_view, ArgumentKind> required[] = {
        {code, ArgumentKind::Code}, {element_id, ArgumentKind::ElementId}, {message, ArgumentKind::Message}};
    for (const auto& [text, argument] : required) {
        if (trim_whitespace(text).empty()) {
            error = ErrorInfo{};
            error.code = Status::Argument;
            error.argument = argument;
            error.message = "Value must not be blank";
            return Status::Argument;
        }
    }
    out = ValidationIssue{severity, std::string(code), element_kind, std::string(element_id), std::string(message)};
    return Status::Ok;
}

std::string ValidationIssue::to_string() const {
    return std::string(htn::to_string(severity)) + " [" + code + "] " + std::string(htn::to_string(element_kind)) + " "
           + element_id + ": " + message;
}

ValidationReport::ValidationReport(std::vector<ValidationIssue> issues) {
    issues_.reserve(issues.size());
    for (const Severity severity : {Severity::Error, Severity::Warning, Severity::Info}) {
        for (ValidationIssue& issue : issues) {
            if (issue.severity == severity) {
                issues_.push_back(std::move(issue));
            }
        }
    }
}

int32_t ValidationReport::count(Severity severity) const {
    return static_cast<int32_t>(std::count_if(
        issues_.begin(), issues_.end(), [&](const ValidationIssue& issue) { return issue.severity == severity; }));
}

std::vector<ValidationIssue> ValidationReport::issues_for(ValidationElementKind kind,
                                                          std::string_view element_id) const {
    std::vector<ValidationIssue> found;
    for (const ValidationIssue& issue : issues_) {
        if (issue.element_kind == kind && issue.element_id == element_id) {
            found.push_back(issue);
        }
    }
    return found;
}

ValidationReport ValidationReport::merge(const ValidationReport& other) const {
    std::vector<ValidationIssue> all = issues_;
    all.insert(all.end(), other.issues_.begin(), other.issues_.end());
    return ValidationReport(std::move(all));
}

std::string ValidationReport::to_string() const {
    if (issues_.empty()) {
        return "No issues.";
    }
    std::string text;
    for (std::size_t i = 0; i < issues_.size(); ++i) {
        text.append(i > 0 ? "\n" : "").append(issues_[i].to_string());
    }
    return text;
}

DomainValidator::DomainValidator(const ActionIdCatalog* catalog,
                                 std::vector<std::shared_ptr<const ValidationRule>> additional_rules)
    : catalog_(catalog), additional_rules_(std::move(additional_rules)) {}

ValidationReport DomainValidator::validate(const Domain& domain) const {
    std::vector<ValidationIssue> issues;
    primitive_without_action(domain, issues);
    if (catalog_ != nullptr) {
        unregistered_action(domain, *catalog_, issues);
    }
    method_id_prefix(domain, issues);
    precondition_invariant_same_key(domain, issues);
    method_without_subtasks(domain, issues);
    invariant_written_in_subtree(domain, issues);
    unguarded_recursion(domain, issues);
    opaque_logic(domain, issues);
    for (const std::shared_ptr<const ValidationRule>& rule : additional_rules_) {
        if (rule != nullptr) {
            rule->check(domain, issues);
        }
    }
    return ValidationReport(std::move(issues));
}

}  // namespace htn
