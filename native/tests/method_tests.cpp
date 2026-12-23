// Methods (#11, C# MethodTests): construction, subtasks, feasibility and invariants. A method object
// is a MethodDefinition attached to a compound; a subtask that is not a primitive or compound of the
// definition (the C# foreign ITask or null) makes the definition malformed (Argument).
#include <memory>
#include <optional>
#include <string>
#include <vector>

#include "domain_support.hpp"
#include "htn/domain.hpp"
#include "test_framework.hpp"

using htn::Status;
using htn::Value;
using htn_test::Graph;

namespace {

struct Built {
    Status status = Status::Ok;
    std::unique_ptr<htn::Domain> domain;
    std::vector<std::string> problems;
};

// A domain with one compound holding the method `id` (pre and inv: Bool `key = expected` constraints).
Built method(const std::string& id, const std::string& name = "Method", const char* pre_key = nullptr,
             bool pre_value = true, const char* inv_key = nullptr, int64_t inv_value = 0,
             std::vector<htn::TaskRef> subtasks = {}) {
    Graph g;
    std::vector<int32_t> pre;
    std::vector<int32_t> inv;
    if (pre_key != nullptr) {
        const htn::KeyId key = g.key(pre_key);
        pre.push_back(g.named("Pre", [&](htn::ConditionListBuilder& c) { c.is(key, Value::from_bool(pre_value)); }));
    }
    if (inv_key != nullptr) {
        const htn::KeyId key = g.key(inv_key);
        inv.push_back(g.named("Inv", [&](htn::ConditionListBuilder& c) { c.is(key, Value::from_int(inv_value)); }));
    }
    const int32_t owner = g.compound("owner", "Owner");
    g.attach(owner, g.method(id, name, pre, std::move(subtasks), inv));
    Built built;
    built.status = g.create("d", "D", {owner}, built.domain, built.problems);
    return built;
}

bool feasible(const Built& built, htn::KeyId key, const Value& value) {
    htn::WorldState state(built.domain->symbols());
    state.set(key, value);
    bool result = true;
    htn::ErrorInfo error;
    built.domain->is_feasible(0, state, nullptr, result, error);
    return result;
}

}  // namespace

HTN_TEST(Constructor_SpecIdFormat_IsAccepted) {
    const Built built = method("ensure_has_key.acquire_key");
    HTN_CHECK(built.domain != nullptr && built.domain->method(0).id == "ensure_has_key.acquire_key");
}

HTN_TEST(Constructor_InvalidId_ThrowsDomainDefinitionException) {
    const Built built = method("Attack.Fire");
    HTN_CHECK(built.status == Status::Definition
              && built.problems
                     == std::vector<std::string>{"Invalid method ID 'Attack.Fire': expected compound.method "
                                                 "in lowercase letters, digits and underscores"});
}

HTN_TEST(Constructor_BlankName_ThrowsDomainDefinitionException) {
    const Built built = method("attack.fire", "");
    HTN_CHECK(built.problems == std::vector<std::string>{"Blank name for method 'attack.fire'"});
}

HTN_TEST(Constructor_UnknownTaskImplementation_ThrowsUnknownTaskTypeException) {
    const Built built =
        method("attack.fire", "Fire", nullptr, true, nullptr, 0, {htn::TaskRef{static_cast<htn::TaskKind>(7), 0}});
    HTN_CHECK(built.status == Status::Argument);
}

HTN_TEST(Constructor_NullSubtask_ThrowsArgumentNullException) {
    const Built built = method("attack.fire", "Fire", nullptr, true, nullptr, 0, {Graph::p(3)});
    HTN_CHECK(built.status == Status::Argument);
}

HTN_TEST(Constructor_NoSubtasks_IsAllowed) {
    const Built built = method("ensure_has_key.already_has_key");
    HTN_CHECK(built.domain != nullptr && built.domain->method(0).subtasks.empty());
}

HTN_TEST(Constructor_NoInvariants_HasEmptyInvariants) {
    const Built built = method("attack.fire");
    HTN_CHECK(built.domain != nullptr && built.domain->method(0).invariants.empty());
}

HTN_TEST(IsFeasible_PreconditionFails_IsFalse) {
    const Built built = method("route.safe", "Method", "ready", true);
    HTN_CHECK(!feasible(built, 0, Value::from_bool(false)));
}

HTN_TEST(IsFeasible_InvariantFails_IsFalse) {
    Graph g;
    const htn::KeyId danger = g.key("danger");
    const int32_t dangerous =
        g.named("Dangerous", [&](htn::ConditionListBuilder& c) { c.is(danger, Value::from_bool(true)); });
    const int32_t route = g.compound("route", "Route");
    g.attach(route, g.method("route.safe", "Method", {}, {}, {dangerous}));
    Built built;
    built.domain = g.domain("d", "D", {route});
    HTN_CHECK(!feasible(built, danger, Value::from_bool(false)));
}

HTN_TEST(IsFeasible_SameKeyInPreconditionAndInvariant_EvaluatesBoth) {
    Graph g;
    const htn::KeyId x = g.key("x");
    const int32_t one = g.named("X is one", [&](htn::ConditionListBuilder& c) { c.is(x, Value::from_int(1)); });
    const int32_t two = g.named("X is two", [&](htn::ConditionListBuilder& c) { c.is(x, Value::from_int(2)); });
    const int32_t route = g.compound("route", "Route");
    g.attach(route, g.method("route.safe", "Method", {one}, {}, {two}));
    Built built;
    built.domain = g.domain("d", "D", {route});
    HTN_CHECK(!feasible(built, x, Value::from_int(1)));
}

HTN_TEST(AreInvariantsSatisfied_FailingPrecondition_IsTrue) {
    const Built built = method("route.safe", "Method", "ready", true);
    htn::WorldState state(built.domain->symbols());
    state.set(0, Value::from_bool(false));
    bool satisfied = false;
    htn::ErrorInfo error;
    built.domain->are_invariants_satisfied(0, state, nullptr, satisfied, error);
    HTN_CHECK(satisfied);
}
