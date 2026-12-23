// The C ABI: conformance fixture 01-key-door-single-plan (the domain and the expected plan are
// transcribed from conformance/fixtures/01-key-door-single-plan.json, every precondition list a
// constraint and every effect list an effect set referenced by its task; a fixture loader belongs
// to the native conformance runner), then values, strings, trials and error messages.
#include <algorithm>
#include <cstring>
#include <map>
#include <string>
#include <vector>

#include "htn/htn.h"
#include "test_framework.hpp"

extern "C" int32_t htn_c_header_abi_version(void);

namespace {

struct Fact {
    const char* key;
    bool value;
};

struct PrimitiveSpec {
    const char* id;
    std::vector<Fact> pre;
    std::vector<Fact> eff;
};

struct MethodSpec {
    const char* compound;
    const char* id;
    std::vector<Fact> pre;
    std::vector<const char*> subtasks;
};

htn_value bool_value(bool b) {
    htn_value v{};
    v.kind = HTN_KIND_BOOL;
    v.u.i = b ? 1 : 0;
    return v;
}

// Copies text out of the ABI into a string.
template <typename Read>
std::string text(Read read) {
    char buffer[256];
    int32_t length = 0;
    return read(buffer, 256, &length) == HTN_OK ? std::string(buffer, static_cast<std::size_t>(length)) : "<error>";
}

// Builds and destroys `builder`; the domain, or nullptr.
htn_domain* finish(htn_builder* builder) {
    htn_domain* domain = nullptr;
    htn_builder_build(builder, &domain);
    htn_builder_destroy(builder);
    return domain;
}

// A constraint object `name` of `facts` (each `key = value`).
int32_t facts_constraint(htn_builder* builder, std::map<std::string, int32_t>& keys, const std::string& name,
                         const std::vector<Fact>& facts) {
    std::vector<htn_condition> conditions;
    for (const Fact& f : facts) {
        conditions.push_back(htn_condition{keys[f.key], HTN_COND_EQUAL, bool_value(f.value)});
    }
    int32_t id = -1;
    htn_builder_new_constraint(builder, name.c_str(), conditions.data(), static_cast<int32_t>(conditions.size()), &id);
    return id;
}

// The key-door domain of fixture 01, declared through the builder calls; `gate` names a method whose
// precondition is one free-logic callback instead of data conditions (nullptr for none).
struct KeyDoor {
    htn_domain* domain = nullptr;
    std::map<std::string, int32_t> keys;
    htn_task_ref root{HTN_TASK_COMPOUND, -1};

    KeyDoor(const char* gate, htn_check_fn check, void* user) {
        htn_builder* builder = htn_builder_create("Key Door", "key_door");
        for (const char* key : {"has_key", "at_key", "at_door", "door_open", "done"}) {
            htn_builder_intern_key(builder, key, &keys[key]);
        }
        const std::vector<PrimitiveSpec> primitives = {
            {"go_to_key", {{"has_key", false}}, {{"at_key", true}, {"at_door", false}}},
            {"pickup_key", {{"at_key", true}, {"has_key", false}}, {{"has_key", true}}},
            {"go_to_door", {{"has_key", true}, {"door_open", false}}, {{"at_door", true}, {"at_key", false}}},
            {"open_door", {{"at_door", true}, {"has_key", true}, {"door_open", false}}, {{"door_open", true}}},
            {"go_to_goal", {{"door_open", true}, {"done", false}}, {{"done", true}, {"at_door", false}}},
        };
        std::map<std::string, int32_t> compounds;
        for (const char* id : {"escape", "ensure_has_key", "ensure_door_open"}) {
            htn_builder_compound(builder, id, id, &compounds[id]);
        }
        const std::vector<MethodSpec> specs = {
            {"escape", "escape.exit_through_open_door", {{"done", false}, {"door_open", true}}, {"go_to_goal"}},
            {"escape",
             "escape.prepare_and_exit",
             {{"done", false}, {"door_open", false}},
             {"ensure_has_key", "ensure_door_open", "go_to_goal"}},
            {"ensure_has_key", "ensure_has_key.already_has_key", {{"has_key", true}}, {}},
            {"ensure_has_key", "ensure_has_key.acquire_key", {{"has_key", false}}, {"go_to_key", "pickup_key"}},
            {"ensure_door_open", "ensure_door_open.already_open", {{"door_open", true}}, {}},
            {"ensure_door_open",
             "ensure_door_open.open_door",
             {{"door_open", false}, {"has_key", true}},
             {"go_to_door", "open_door"}},
        };
        std::map<std::string, bool> declared;
        for (const MethodSpec& m : specs) {
            int32_t method = -1;
            htn_builder_method(builder, compounds[m.compound], m.id, m.id, &method);
            int32_t pre = -1;
            if (gate != nullptr && std::strcmp(gate, m.id) == 0) {
                htn_builder_new_constraint_callback(builder, (std::string(m.id) + " pre").c_str(), HTN_LOGIC_LAMBDA,
                                                    "capi_tests.cpp", 1, check, user, &pre);
            } else {
                pre = facts_constraint(builder, keys, std::string(m.id) + " pre", m.pre);
            }
            htn_builder_condition(builder, method, pre);
            for (const char* sub : m.subtasks) {
                if (compounds.count(sub) != 0) {
                    htn_builder_call(builder, method, sub);
                } else if (declared[sub]) {
                    htn_builder_use_primitive(builder, method, sub);
                } else {
                    declared[sub] = true;
                    declare(builder, method,
                            *std::find_if(primitives.begin(), primitives.end(),
                                          [&](const PrimitiveSpec& p) { return std::strcmp(p.id, sub) == 0; }));
                }
            }
        }
        domain = finish(builder);
        htn_domain_find_compound(domain, "escape", &root.index);
    }

    ~KeyDoor() { htn_domain_destroy(domain); }

    void declare(htn_builder* builder, int32_t method, const PrimitiveSpec& p) {
        int32_t task = -1;
        htn_builder_action(builder, method, p.id, p.id, &task);
        htn_builder_do(builder, task, (std::string("demo.") + p.id).c_str());
        htn_builder_primitive_condition(builder, task,
                                        facts_constraint(builder, keys, std::string(p.id) + " pre", p.pre));
        std::vector<htn_effect> effects;
        for (const Fact& f : p.eff) {
            htn_effect e{};
            e.key = keys[f.key];
            e.op = HTN_EFFECT_SET;
            e.operand = bool_value(f.value);
            effects.push_back(e);
        }
        int32_t set = -1;
        htn_builder_new_effect_set(builder, (std::string(p.id) + " eff").c_str(), HTN_EFFECT_TYPE_PLAN_ONLY,
                                   effects.data(), static_cast<int32_t>(effects.size()), &set);
        htn_builder_effect(builder, task, set);
    }

    int32_t method(const char* id) const {
        int32_t index = -1;
        htn_domain_find_method(domain, id, &index);
        return index;
    }

    htn_state* initial_state() {
        htn_state* state = htn_state_create(domain);
        for (const auto& entry : keys) {
            const htn_value v = bool_value(false);
            htn_state_set(state, entry.second, &v);
        }
        return state;
    }

    // Plans from the fixture's initial state; returns the status and fills task IDs and records.
    int32_t plan(std::vector<std::string>& plan_names, std::vector<std::string>& record_text, void* context) {
        htn_state* state = initial_state();
        htn_planner* planner = htn_planner_create(domain, nullptr, 64);
        const int32_t status = htn_plan(planner, state, &root, 1, context);
        int32_t ids[16];
        int32_t count = 0;
        htn_planner_tasks(planner, ids, 16, &count);
        for (int32_t i = 0; i < count; ++i) {
            plan_names.push_back(
                text([&](char* b, int32_t c, int32_t* l) { return htn_primitive_id_utf8(domain, ids[i], b, c, l); }));
        }
        htn_record records[16];
        htn_planner_records(planner, records, 16, &count);
        for (int32_t i = 0; i < count; ++i) {
            const htn_record& r = records[i];
            record_text.push_back(
                text([&](char* b, int32_t c, int32_t* l) { return htn_method_id_utf8(domain, r.method, b, c, l); })
                + " " + text([&](char* b, int32_t c, int32_t* l) {
                      return htn_compound_id_utf8(domain, r.compound, b, c, l);
                  })
                + " [" + std::to_string(r.start) + "," + std::to_string(r.end) + ") depth " + std::to_string(r.depth));
        }
        htn_planner_destroy(planner);
        htn_state_destroy(state);
        return status;
    }
};

const std::vector<std::string> kFixturePlan = {"go_to_key", "pickup_key", "go_to_door", "open_door", "go_to_goal"};

const std::vector<std::string> kFixtureRecords = {
    "ensure_has_key.acquire_key ensure_has_key [0,2) depth 1",
    "ensure_door_open.open_door ensure_door_open [2,4) depth 1",
    "escape.prepare_and_exit escape [0,5) depth 0",
};

// Callback equivalent of `has_key = false`; `user` points at the key id, `context` at a call counter.
int32_t has_no_key(const htn_state* state, void* user, void* context) {
    ++*static_cast<int*>(context);
    htn_value v{};
    const int32_t found = htn_state_get(state, *static_cast<int32_t*>(user), &v);
    return found == 1 && v.kind == HTN_KIND_BOOL && v.u.i == 0 ? 1 : 0;
}

int32_t always_false(const htn_state*, void*, void*) { return 0; }

int32_t fails(const htn_state*, void*, void*) { return -3; }

struct Reentry {
    htn_planner* planner;
    htn_state* state;
    htn_task_ref root;
    int32_t inner_status;
};

int32_t plans_again(const htn_state*, void*, void* context) {
    auto* r = static_cast<Reentry*>(context);
    r->inner_status = htn_plan(r->planner, r->state, &r->root, 1, nullptr);
    return 1;
}

}  // namespace

HTN_TEST(Fixture01_DataConditions_PlansTheFixtureTasks) {
    KeyDoor d(nullptr, nullptr, nullptr);
    std::vector<std::string> plan, records;
    d.plan(plan, records, nullptr);
    HTN_CHECK(plan == kFixturePlan);
}

HTN_TEST(Fixture01_DataConditions_EmitsTheFixtureRecords) {
    KeyDoor d(nullptr, nullptr, nullptr);
    std::vector<std::string> plan, records;
    d.plan(plan, records, nullptr);
    HTN_CHECK(records == kFixtureRecords);
}

HTN_TEST(Fixture01_FreeLogicPrecondition_PlansTheFixtureTasks) {
    int32_t has_key = 0;
    KeyDoor d("ensure_has_key.acquire_key", &has_no_key, &has_key);
    has_key = d.keys["has_key"];
    int calls = 0;
    std::vector<std::string> plan, records;
    d.plan(plan, records, &calls);
    HTN_CHECK(plan == kFixturePlan && calls == 1);
}

HTN_TEST(Fixture01_FreeLogicReturningFalse_LeavesNoPlan) {
    KeyDoor d("ensure_has_key.acquire_key", &always_false, nullptr);
    std::vector<std::string> plan, records;
    HTN_CHECK(d.plan(plan, records, nullptr) == HTN_NO_PLAN);
}

HTN_TEST(Fixture01_FailingCallback_ReturnsCallbackErrorWithMethodAndCode) {
    KeyDoor d("ensure_has_key.acquire_key", &fails, nullptr);
    htn_state* state = d.initial_state();
    htn_planner* planner = htn_planner_create(d.domain, nullptr, 64);
    const int32_t status = htn_plan(planner, state, &d.root, 1, nullptr);
    htn_error error{};
    htn_planner_last_error(planner, &error);
    HTN_CHECK(status == HTN_ERR_CALLBACK && error.a == -3 && error.element == d.method("ensure_has_key.acquire_key")
              && error.element_kind == HTN_ELEMENT_METHOD);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
}

HTN_TEST(Capi_SmallBuffer_ReturnsCapacityAndTheNeededCount) {
    KeyDoor d(nullptr, nullptr, nullptr);
    htn_state* state = d.initial_state();
    htn_planner* planner = htn_planner_create(d.domain, nullptr, 64);
    htn_plan(planner, state, &d.root, 1, nullptr);
    int32_t ids[2];
    int32_t count = 0;
    const int32_t status = htn_planner_tasks(planner, ids, 2, &count);
    HTN_CHECK(status == HTN_ERR_CAPACITY && count == 5);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
}

HTN_TEST(Capi_AddOnMissingKey_ReportsMissingKeyWithKeyAndOperator) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    int32_t gold = -1, compound = -1, method = -1, earn = -1;
    htn_builder_intern_key(builder, "gold", &gold);
    htn_builder_compound(builder, "Work", nullptr, &compound);
    htn_builder_method(builder, compound, "Earn", nullptr, &method);
    htn_builder_action(builder, method, "Earn", nullptr, &earn);
    htn_effect add{};
    add.key = gold;
    add.op = HTN_EFFECT_ADD;
    add.operand.kind = HTN_KIND_INT;
    add.operand.u.i = 1;
    int32_t set = -1;
    htn_builder_add_effect_set(builder, "Earn", HTN_EFFECT_TYPE_PLAN_ONLY, &add, 1, &set);
    htn_builder_effect_named(builder, earn, "Earn");
    htn_domain* domain = finish(builder);
    htn_state* state = htn_state_create(domain);
    htn_planner* planner = htn_planner_create(domain, nullptr, 64);
    const htn_task_ref root{HTN_TASK_PRIMITIVE, 0};
    const int32_t status = htn_plan(planner, state, &root, 1, nullptr);
    htn_error error{};
    htn_planner_last_error(planner, &error);
    HTN_CHECK(status == HTN_ERR_MISSING_KEY && error.key == gold && error.op == HTN_EFFECT_ADD && error.element == 0
              && error.element_kind == HTN_ELEMENT_PRIMITIVE && error.group == set
              && error.group_kind == HTN_GROUP_EFFECT_SET);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_AddAfterBuild_IsFrozen) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    htn_domain* domain = nullptr;
    htn_builder_build(builder, &domain);
    int32_t compound = -1;
    HTN_CHECK(htn_builder_compound(builder, "Late", nullptr, &compound) == HTN_ERR_FROZEN
              && htn_builder_build(builder, &domain) == HTN_ERR_FROZEN
              && text([&](char* b, int32_t c, int32_t* l) { return htn_builder_last_error_message(builder, b, c, l); })
                     == "The builder has already built its domain");
    htn_builder_destroy(builder);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_DepthLimitOutOfRange_CreatesNoPlanner) {
    htn_domain* domain = finish(htn_builder_create("D", nullptr));
    HTN_CHECK(htn_planner_create(domain, nullptr, 1025) == nullptr);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_PlanFromInsideACallback_IsReentrant) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    int32_t root = -1, method = -1, again = -1;
    htn_builder_compound(builder, "r", nullptr, &root);
    htn_builder_method(builder, root, "m", nullptr, &method);
    htn_builder_new_constraint_callback(builder, "Again", HTN_LOGIC_LAMBDA, "", 0, &plans_again, nullptr, &again);
    htn_builder_condition(builder, method, again);
    htn_domain* domain = finish(builder);
    htn_state* state = htn_state_create(domain);
    htn_planner* planner = htn_planner_create(domain, nullptr, 64);
    Reentry reentry{planner, state, htn_task_ref{HTN_TASK_COMPOUND, 0}, HTN_OK};
    htn_plan(planner, state, &reentry.root, 1, &reentry);
    HTN_CHECK(reentry.inner_status == HTN_ERR_REENTRANT);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_StateGetOnMissingKey_ReturnsZero) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    int32_t key = -1;
    htn_builder_intern_key(builder, "k", &key);
    htn_domain* domain = finish(builder);
    htn_state* state = htn_state_create(domain);
    htn_value v{};
    HTN_CHECK(htn_state_get(state, key, &v) == 0);
    htn_state_destroy(state);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_HeaderCompiledAsC_ReportsTheAbiVersion) { HTN_CHECK(htn_c_header_abi_version() == htn_abi_version()); }

namespace {

htn_value int_value(int64_t i) {
    htn_value v{};
    v.kind = HTN_KIND_INT;
    v.u.i = i;
    return v;
}

htn_value float_value(double f) {
    htn_value v{};
    v.kind = HTN_KIND_FLOAT;
    v.u.f = f;
    return v;
}

htn_value string_value(int32_t id) {
    htn_value v{};
    v.kind = HTN_KIND_STRING;
    v.u.i = id;
    return v;
}

// A frozen domain with keys "name" (0) and "gold" (1), the literal "guard" (0), and one state.
struct StringWorld {
    htn_builder* builder = htn_builder_create("D", nullptr);
    htn_domain* domain = nullptr;
    htn_state* state = nullptr;
    int32_t name = -1;
    int32_t gold = -1;
    int32_t guard = -1;

    StringWorld() {
        htn_builder_intern_key(builder, "name", &name);
        htn_builder_intern_key(builder, "gold", &gold);
        htn_builder_intern_string(builder, "guard", &guard);
        htn_builder_build(builder, &domain);
        state = htn_state_create(domain);
    }

    ~StringWorld() {
        htn_state_destroy(state);
        htn_domain_destroy(domain);
        htn_builder_destroy(builder);
    }

    std::string message() const {
        char buffer[256];
        int32_t length = 0;
        htn_state_last_error_message(state, buffer, 256, &length);
        return std::string(buffer, static_cast<std::size_t>(length));
    }
};

}  // namespace

HTN_TEST(Capi_SetStringOfALiteral_ReadsBackTheLiteralId) {
    StringWorld w;
    htn_state_set_string(w.state, w.name, "guard");
    htn_value v{};
    htn_state_get(w.state, w.name, &v);
    HTN_CHECK(v.kind == HTN_KIND_STRING && v.u.i == w.guard);
}

HTN_TEST(Capi_StringUtf8_RuntimeText_CopiesTheText) {
    StringWorld w;
    int32_t id = -1;
    htn_state_intern_string(w.state,
                            "th\xC3\xAD"
                            "ef",
                            &id);
    char buffer[16];
    int32_t length = 0;
    const int32_t status = htn_state_string_utf8(w.state, id, buffer, 16, &length);
    HTN_CHECK(status == HTN_OK && id == 1 && length == 6
              && std::strcmp(buffer,
                             "th\xC3\xAD"
                             "ef")
                     == 0);
}

HTN_TEST(Capi_StringUtf8_SmallBuffer_ReturnsCapacityAndTheLength) {
    StringWorld w;
    char buffer[5];
    int32_t length = 0;
    const int32_t status = htn_state_string_utf8(w.state, w.guard, buffer, 5, &length);
    HTN_CHECK(status == HTN_ERR_CAPACITY && length == 5);
}

HTN_TEST(Capi_ApplyDivideByZero_ReportsTheCoreMessage) {
    StringWorld w;
    const htn_value one = int_value(1);
    const htn_value zero = int_value(0);
    htn_value out{};
    const int32_t status = htn_state_apply(w.state, &one, HTN_EFFECT_DIVIDE, &zero, &out);
    HTN_CHECK(status == HTN_ERR_DIVIDE_BY_ZERO && w.message() == "Cannot divide by zero");
}

HTN_TEST(Capi_ApplyFloorDivide_ReturnsTheFlooredInt) {
    StringWorld w;
    const htn_value a = int_value(-7);
    const htn_value b = int_value(2);
    htn_value out{};
    htn_state_apply(w.state, &a, HTN_EFFECT_FLOOR_DIVIDE, &b, &out);
    HTN_CHECK(out.kind == HTN_KIND_INT && out.u.i == -4);
}

HTN_TEST(Capi_CompareOrderingOnString_IsTypeErrorWithMessage) {
    StringWorld w;
    const htn_value text = string_value(w.guard);
    const htn_value one = int_value(1);
    int32_t result = -1;
    const int32_t status = htn_state_compare(w.state, &text, HTN_COND_LESS, &one, &result);
    HTN_CHECK(status == HTN_ERR_TYPE && w.message() == "Operator '<' requires numeric values. Got String and Int.");
}

HTN_TEST(Capi_CompareUnknownStringId_IsArgument) {
    StringWorld w;
    const htn_value text = string_value(7);
    int32_t result = -1;
    HTN_CHECK(htn_state_compare(w.state, &text, HTN_COND_EQUAL, &text, &result) == HTN_ERR_ARGUMENT);
}

HTN_TEST(Capi_CloseOuterTrialFirst_IsInvalidOperationWithMessage) {
    StringWorld w;
    int64_t outer = 0;
    int64_t inner = 0;
    htn_state_begin_trial(w.state, &outer);
    htn_state_begin_trial(w.state, &inner);
    const int32_t status = htn_state_close_trial(w.state, outer);
    HTN_CHECK(status == HTN_ERR_INVALID_OPERATION && htn_state_trial_depth(w.state) == 2
              && w.message() == "Trials must be disposed in reverse order of creation");
}

HTN_TEST(Capi_RolledBackTrial_RestoresTheStateAndBumpsTheVersionOnce) {
    StringWorld w;
    const htn_value one = int_value(1);
    htn_state_set(w.state, w.gold, &one);
    int64_t trial = 0;
    htn_state_begin_trial(w.state, &trial);
    htn_state_set_string(w.state, w.name, "bob");
    htn_state_set(w.state, w.gold, &one);
    htn_state_close_trial(w.state, trial);
    int64_t version = 0;
    htn_state_version(w.state, &version);
    HTN_CHECK(htn_state_count(w.state) == 1 && version == 4 && htn_state_trial_open(w.state, trial) == 0);
}

HTN_TEST(Capi_StateCopy_KeepsOverflowStringsAndStartsAtVersionZero) {
    StringWorld w;
    htn_state_set_string(w.state, w.name, "bob");
    htn_state* copy = htn_state_copy(w.state);
    htn_value v{};
    htn_state_get(copy, w.name, &v);
    char buffer[8];
    int32_t length = 0;
    htn_state_string_utf8(copy, static_cast<int32_t>(v.u.i), buffer, 8, &length);
    int64_t version = -1;
    htn_state_version(copy, &version);
    HTN_CHECK(std::strcmp(buffer, "bob") == 0 && version == 0);
    htn_state_destroy(copy);
}

HTN_TEST(Capi_ValueText_Float_IsTheCSharpText) {
    StringWorld w;
    const htn_value third = float_value(1.0 / 3.0);
    char buffer[32];
    int32_t length = 0;
    htn_state_value_text_utf8(w.state, &third, buffer, 32, &length);
    HTN_CHECK(std::strcmp(buffer, "0.33333333333333331") == 0);
}

HTN_TEST(Capi_StateText_ListsKeysInOrdinalOrder) {
    StringWorld w;
    const htn_value two = float_value(2.0);
    htn_state_set(w.state, w.gold, &two);
    htn_state_set_string(w.state, w.name, "guard");
    char buffer[64];
    int32_t length = 0;
    htn_state_text_utf8(w.state, buffer, 64, &length);
    HTN_CHECK(std::strcmp(buffer, "WorldState(gold: 2.0, name: guard)") == 0);
}

namespace {

htn_effect make_effect(int32_t key, int32_t op, const htn_value& operand) {
    htn_effect e{};
    e.key = key;
    e.op = op;
    e.operand = operand;
    return e;
}

htn_effect with_default(htn_effect e, const htn_value& default_value) {
    e.has_default = 1;
    e.default_value = default_value;
    return e;
}

// A builder with key "gold" and one primitive "earn" whose only effect set holds `effect`, then its domain.
struct EarnWorld {
    htn_builder* builder = htn_builder_create("D", nullptr);
    htn_domain* domain = nullptr;
    int32_t gold = -1;
    htn_task_ref earn{HTN_TASK_PRIMITIVE, 0};
    int32_t added = HTN_OK;

    explicit EarnWorld(htn_effect effect) {
        int32_t compound = -1, method = -1, primitive = -1;
        htn_builder_intern_key(builder, "gold", &gold);
        htn_builder_compound(builder, "Work", nullptr, &compound);
        htn_builder_method(builder, compound, "Earn", nullptr, &method);
        htn_builder_action(builder, method, "Earn", nullptr, &primitive);
        effect.key = gold;
        int32_t set = -1;
        added = htn_builder_add_effect_set(builder, "Earn", HTN_EFFECT_TYPE_PLAN_ONLY, &effect, 1, &set);
        if (added == HTN_OK) {
            htn_builder_effect_named(builder, primitive, "Earn");
        }
    }

    ~EarnWorld() {
        htn_builder_destroy(builder);
        htn_domain_destroy(domain);
    }

    htn_domain* built() {
        htn_builder_build(builder, &domain);
        return domain;
    }

    std::string builder_message() const {
        return text([&](char* b, int32_t c, int32_t* l) { return htn_builder_last_error_message(builder, b, c, l); });
    }
};

}  // namespace

HTN_TEST(Capi_MultiplyEffectInAPlan_WritesTheProduct) {
    EarnWorld w(with_default(make_effect(0, HTN_EFFECT_MULTIPLY, int_value(3)), int_value(2)));
    htn_state* state = htn_state_create(w.built());
    htn_planner* planner = htn_planner_create(w.domain, nullptr, 64);
    const int32_t status = htn_plan(planner, state, &w.earn, 1, nullptr);
    HTN_CHECK(w.added == HTN_OK && status == HTN_OK && htn_planner_planned_roots(planner) == 1);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
}

HTN_TEST(Capi_PlannerOverflow_ReportsTheCoreMessage) {
    EarnWorld w(make_effect(0, HTN_EFFECT_POWER, int_value(2)));
    htn_state* state = htn_state_create(w.built());
    const htn_value big = int_value(INT64_MAX);
    htn_state_set(state, w.gold, &big);
    htn_planner* planner = htn_planner_create(w.domain, nullptr, 64);
    const int32_t status = htn_plan(planner, state, &w.earn, 1, nullptr);
    char buffer[128];
    int32_t length = 0;
    htn_planner_last_error_message(planner, buffer, 128, &length);
    HTN_CHECK(status == HTN_ERR_OVERFLOW
              && std::strcmp(buffer, "Operator '**' overflows a 64-bit integer: 9223372036854775807 ** 2.") == 0);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
}

HTN_TEST(Capi_EffectOperatorOutsideTheEnum_IsArgument) {
    EarnWorld w(make_effect(0, HTN_EFFECT_NOT + 1, int_value(1)));
    htn_error error{};
    htn_builder_last_error(w.builder, &error);
    HTN_CHECK(w.added == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_OPERATOR && error.op == HTN_EFFECT_NOT + 1
              && error.op_kind == HTN_OP_EFFECT && w.builder_message() == "Invalid effect operator");
}

HTN_TEST(Capi_DivideByZeroEffect_IsRejectedWithTheCoreMessage) {
    EarnWorld w(make_effect(0, HTN_EFFECT_DIVIDE, int_value(0)));
    htn_error error{};
    htn_builder_last_error(w.builder, &error);
    HTN_CHECK(w.added == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_VALUE
              && w.builder_message() == "Operator '/' on key 'gold' would divide by zero."
              && htn_domain_effect_set_count(w.built()) == 0);
}

HTN_TEST(Capi_EffectWithMalformedDefault_IsArgumentAboutTheDefault) {
    htn_effect effect = with_default(make_effect(0, HTN_EFFECT_ADD, int_value(1)), int_value(0));
    effect.default_value.kind = 7;
    EarnWorld w(effect);
    htn_error error{};
    htn_builder_last_error(w.builder, &error);
    HTN_CHECK(w.added == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_DEFAULT);
}

namespace {

// A frozen domain: keys x (0), y (1), Name (2); literal "Bob" (0); constraints A {x = 1, y = 2},
// B {x = 3}, Is Bob {Name = "Bob"}, and the callback constraint Gate (its answer in `answer`); effect
// sets Shoot {x - 1 (default 10), y = true} and Gate Effect (a callback writing y = 5); one state.
struct ReportWorld {
    htn_builder* builder = htn_builder_create("D", nullptr);
    htn_domain* domain = nullptr;
    htn_state* state = nullptr;
    int32_t x = -1, y = -1, name = -1, bob = -1;
    int32_t a = -1, b = -1, is_bob = -1, gate = -1, shoot = -1, gate_effect = -1;
    int32_t answer = 1;

    static int32_t check(const htn_state*, void* user, void*) { return *static_cast<int32_t*>(user); }

    static int32_t write(htn_state* target, void* user, void* context) {
        const htn_value five = int_value(5);
        htn_state_set(target, static_cast<ReportWorld*>(user)->y, &five);
        if (context != nullptr) {
            int64_t trial = 0;
            htn_state_begin_trial(target, &trial);
        }
        return 0;
    }

    ReportWorld() {
        htn_builder_intern_key(builder, "x", &x);
        htn_builder_intern_key(builder, "y", &y);
        htn_builder_intern_key(builder, "Name", &name);
        htn_builder_intern_string(builder, "Bob", &bob);
        const htn_condition a_conditions[] = {{x, HTN_COND_EQUAL, int_value(1)}, {y, HTN_COND_EQUAL, int_value(2)}};
        htn_builder_add_constraint(builder, "A", a_conditions, 2, &a);
        const htn_condition b_condition = {x, HTN_COND_EQUAL, int_value(3)};
        htn_builder_add_constraint(builder, "B", &b_condition, 1, &b);
        const htn_condition bob_condition = {name, HTN_COND_EQUAL, string_value(bob)};
        htn_builder_add_constraint(builder, "Is Bob", &bob_condition, 1, &is_bob);
        htn_builder_add_constraint_callback(builder, "Gate", HTN_LOGIC_LAMBDA, "/src/Domain.cs", 42, &check, &answer,
                                            &gate);
        const htn_effect effects[] = {with_default(make_effect(x, HTN_EFFECT_SUBTRACT, int_value(1)), int_value(10)),
                                      make_effect(y, HTN_EFFECT_SET, bool_value(true))};
        htn_builder_add_effect_set(builder, "Shoot", HTN_EFFECT_TYPE_PLAN_AND_EXECUTE, effects, 2, &shoot);
        htn_builder_add_effect_set_callback(builder, "Gate Effect", HTN_EFFECT_TYPE_PLAN_ONLY, HTN_LOGIC_CLASS,
                                            "Game.GateEffect", 0, &write, this, &gate_effect);
        htn_builder_build(builder, &domain);
        state = htn_state_create(domain);
    }

    ~ReportWorld() {
        htn_state_destroy(state);
        htn_domain_destroy(domain);
        htn_builder_destroy(builder);
    }

    void set(int32_t key, int64_t value) {
        const htn_value v = int_value(value);
        htn_state_set(state, key, &v);
    }

    std::string state_message() const {
        char buffer[256];
        int32_t length = 0;
        htn_state_last_error_message(state, buffer, 256, &length);
        return std::string(buffer, static_cast<std::size_t>(length));
    }

    std::string entry_text(const htn_unsatisfied& entry) const {
        char buffer[128];
        int32_t length = 0;
        htn_unsatisfied_text_utf8(domain, state, &entry, buffer, 128, &length);
        return std::string(buffer, static_cast<std::size_t>(length));
    }
};

}  // namespace

HTN_TEST(Capi_FindUnsatisfiedKeys_RuleTwelve_ReturnsXThenY) {
    ReportWorld w;
    w.set(w.x, 5);
    w.set(w.y, 0);
    const int32_t ids[] = {w.a, w.b};
    int32_t keys[4];
    int32_t count = 0;
    const int32_t status = htn_constraints_find_unsatisfied_keys(w.domain, w.state, ids, 2, nullptr, keys, 4, &count);
    HTN_CHECK(status == HTN_OK && count == 2 && keys[0] == w.x && keys[1] == w.y);
}

HTN_TEST(Capi_FindUnsatisfied_ReportsEntriesWithTheirText) {
    ReportWorld w;
    w.set(w.y, 2);
    const int32_t ids[] = {w.a, w.b};
    htn_unsatisfied entries[4];
    int32_t count = 0;
    const int32_t status = htn_constraints_find_unsatisfied(w.domain, w.state, ids, 2, nullptr, entries, 4, &count);
    HTN_CHECK(status == HTN_OK && count == 2 && entries[0].constraint == w.a && entries[0].key == w.x
              && entries[0].has_actual == 0 && w.entry_text(entries[0]) == "A: x = 1 (missing)"
              && w.entry_text(entries[1]) == "B: x = 3 (missing)");
}

HTN_TEST(Capi_FindUnsatisfied_SmallBuffer_ReturnsCapacityAndTheCount) {
    ReportWorld w;
    const int32_t ids[] = {w.a, w.b};
    htn_unsatisfied entries[1];
    int32_t count = 0;
    const int32_t status = htn_constraints_find_unsatisfied(w.domain, w.state, ids, 2, nullptr, entries, 1, &count);
    HTN_CHECK(status == HTN_ERR_CAPACITY && count == 3);
}

HTN_TEST(Capi_FindUnsatisfied_FailingCallback_IsOneOpaqueEntry) {
    ReportWorld w;
    w.answer = 0;
    htn_unsatisfied entry{};
    int32_t count = 0;
    htn_constraints_find_unsatisfied(w.domain, w.state, &w.gate, 1, nullptr, &entry, 1, &count);
    HTN_CHECK(count == 1 && entry.condition == -1 && entry.key == -1
              && w.entry_text(entry) == "Gate: free logic not satisfied (lambda at Domain.cs:42)");
}

HTN_TEST(Capi_UnsatisfiedText_RuntimeStringActual_IsQuoted) {
    ReportWorld w;
    htn_state_set_string(w.state, w.name, "Al");
    htn_unsatisfied entry{};
    int32_t count = 0;
    htn_constraints_find_unsatisfied(w.domain, w.state, &w.is_bob, 1, nullptr, &entry, 1, &count);
    HTN_CHECK(w.entry_text(entry) == "Is Bob: Name = \"Bob\" (actual \"Al\")");
}

HTN_TEST(Capi_ConstraintsSatisfied_GreaterOnBool_HasThePrefixedMessage) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    int32_t flag = -1, positive = -1;
    htn_builder_intern_key(builder, "Flag", &flag);
    const htn_condition condition = {flag, HTN_COND_GREATER, int_value(0)};
    htn_builder_add_constraint(builder, "Positive", &condition, 1, &positive);
    htn_domain* domain = finish(builder);
    htn_state* state = htn_state_create(domain);
    const htn_value yes = bool_value(true);
    htn_state_set(state, flag, &yes);
    int32_t result = -1;
    const int32_t status = htn_constraints_satisfied(domain, state, &positive, 1, nullptr, &result);
    htn_error error{};
    htn_state_last_error(state, &error);
    char buffer[128];
    int32_t length = 0;
    htn_state_last_error_message(state, buffer, 128, &length);
    HTN_CHECK(status == HTN_ERR_TYPE && error.group == positive && error.group_kind == HTN_GROUP_CONSTRAINT
              && std::strcmp(buffer, "Condition 'Flag > 0': Operator '>' requires numeric values. Got Bool and Int.")
                     == 0);
    htn_state_destroy(state);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_ConstraintsSatisfied_CallbackAnswer_IsTheResult) {
    ReportWorld w;
    w.answer = 0;
    int32_t result = -1;
    const int32_t status = htn_constraints_satisfied(w.domain, w.state, &w.gate, 1, nullptr, &result);
    HTN_CHECK(status == HTN_OK && result == 0);
}

HTN_TEST(Capi_ConstraintsSatisfied_NegativeCallback_IsCallbackNamingTheConstraint) {
    ReportWorld w;
    w.answer = -9;
    int32_t result = -1;
    const int32_t status = htn_constraints_satisfied(w.domain, w.state, &w.gate, 1, nullptr, &result);
    htn_error error{};
    htn_state_last_error(w.state, &error);
    HTN_CHECK(status == HTN_ERR_CALLBACK && error.a == -9 && error.group == w.gate);
}

HTN_TEST(Capi_EffectSetApply_DefaultForMissingKey_StartsFromIt) {
    ReportWorld w;
    const int32_t status = htn_effect_set_apply(w.domain, w.state, w.shoot, nullptr);
    char buffer[64];
    int32_t length = 0;
    htn_state_text_utf8(w.state, buffer, 64, &length);
    HTN_CHECK(status == HTN_OK && std::strcmp(buffer, "WorldState(x: 9, y: true)") == 0);
}

HTN_TEST(Capi_EffectSetApply_CallbackWrites_TrialUndoesThem) {
    ReportWorld w;
    int64_t trial = 0;
    htn_state_begin_trial(w.state, &trial);
    const int32_t status = htn_effect_set_apply(w.domain, w.state, w.gate_effect, nullptr);
    htn_value seen{};
    const int32_t found = htn_state_get(w.state, w.y, &seen);
    htn_state_close_trial(w.state, trial);
    HTN_CHECK(status == HTN_OK && found == 1 && seen.u.i == 5 && htn_state_count(w.state) == 0);
}

HTN_TEST(Capi_EffectSetApply_CallbackOpeningATrial_IsInvalidOperationWithTheCoreMessage) {
    ReportWorld w;
    int marker = 0;
    const int32_t status = htn_effect_set_apply(w.domain, w.state, w.gate_effect, &marker);
    HTN_CHECK(status == HTN_ERR_INVALID_OPERATION
              && w.state_message()
                     == "Free-logic effect set 'Gate Effect' (class Game.GateEffect) changed the trial depth from 0 to "
                        "1; effects must not open or close trials.");
}

HTN_TEST(Capi_EffectSetApply_StateOfAnotherDomain_IsArgument) {
    ReportWorld w;
    ReportWorld other;
    HTN_CHECK(htn_effect_set_apply(w.domain, other.state, w.shoot, nullptr) == HTN_ERR_ARGUMENT);
}

HTN_TEST(Capi_GetConstraint_UnknownName_IsNotFoundWithTheCoreMessage) {
    ReportWorld w;
    int32_t id = -1;
    char message[64];
    int32_t length = 0;
    const int32_t status = htn_domain_get_constraint(w.domain, "Ready", &id, message, 64, &length);
    HTN_CHECK(status == HTN_ERR_NOT_FOUND && std::strcmp(message, "No constraint named 'Ready'") == 0);
}

HTN_TEST(Capi_GetEffectSet_UnknownName_IsNotFoundWithTheCoreMessage) {
    ReportWorld w;
    int32_t id = -1;
    char message[64];
    int32_t length = 0;
    const int32_t status = htn_domain_get_effect_set(w.domain, "Heal", &id, message, 64, &length);
    HTN_CHECK(status == HTN_ERR_NOT_FOUND && std::strcmp(message, "No effect set named 'Heal'") == 0);
}

HTN_TEST(Capi_FindConstraint_NameDifferingInCase_ReturnsZero) {
    ReportWorld w;
    int32_t id = -1;
    HTN_CHECK(htn_domain_find_constraint(w.domain, "b", &id) == 0 && htn_domain_find_constraint(w.domain, "B", &id) == 1
              && id == w.b);
}

HTN_TEST(Capi_AddConstraint_DuplicateName_IsArgumentAboutTheLibrary) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    int32_t first = -1, second = -1;
    htn_builder_add_constraint(builder, "Ready", nullptr, 0, &first);
    const int32_t status = htn_builder_add_constraint(builder, " Ready ", nullptr, 0, &second);
    htn_error error{};
    htn_builder_last_error(builder, &error);
    char buffer[64];
    int32_t length = 0;
    htn_builder_last_error_message(builder, buffer, 64, &length);
    HTN_CHECK(status == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_LIBRARY
              && std::strcmp(buffer, "Duplicate constraint name 'Ready'") == 0);
    htn_builder_destroy(builder);
}

HTN_TEST(Capi_AddConstraint_BuilderErrorBeforeBlankName_ReportsTheCondition) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    int32_t a = -1, id = -1;
    htn_builder_intern_key(builder, "a", &a);
    const htn_condition conditions[] = {{a, HTN_COND_GREATER, bool_value(true)}, {a, 77, int_value(1)}};
    const int32_t status = htn_builder_add_constraint(builder, " ", conditions, 2, &id);
    char buffer[128];
    int32_t length = 0;
    htn_builder_last_error_message(builder, buffer, 128, &length);
    HTN_CHECK(status == HTN_ERR_TYPE
              && std::strcmp(buffer, "Operator '>' requires a numeric expected value for key 'a'. Got Bool.") == 0);
    htn_builder_destroy(builder);
}

HTN_TEST(Capi_AddConstraintCallback_NegativeLine_IsArgumentWithTheLine) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    int32_t id = -1;
    const int32_t status = htn_builder_add_constraint_callback(builder, "Gate", HTN_LOGIC_LAMBDA, "Domain.cs", -3,
                                                               &always_false, nullptr, &id);
    htn_error error{};
    htn_builder_last_error(builder, &error);
    HTN_CHECK(status == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_SOURCE_LINE && error.a == -3);
    htn_builder_destroy(builder);
}

HTN_TEST(Capi_AddEffectSet_UndefinedType_IsArgumentWithTheType) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    int32_t id = -1;
    const int32_t status = htn_builder_add_effect_set(builder, "Shoot", 5, nullptr, 0, &id);
    htn_error error{};
    htn_builder_last_error(builder, &error);
    HTN_CHECK(status == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_TYPE && error.a == 5);
    htn_builder_destroy(builder);
}

HTN_TEST(Capi_ConstraintInfo_DescribesDataAndFreeLogic) {
    ReportWorld w;
    htn_group_info data{};
    htn_group_info opaque{};
    htn_constraint_info(w.domain, w.a, &data);
    htn_constraint_info(w.domain, w.gate, &opaque);
    HTN_CHECK(data.count == 2 && data.opaque == 0 && data.origin_kind == -1 && opaque.count == 0 && opaque.opaque == 1
              && opaque.origin_kind == HTN_LOGIC_LAMBDA && opaque.source_line == 42);
}

HTN_TEST(Capi_EffectSetEffect_ReadsBackTheDefault) {
    ReportWorld w;
    htn_effect effect{};
    htn_effect_set_effect(w.domain, w.shoot, 0, &effect);
    char buffer[64];
    int32_t length = 0;
    htn_effect_set_effect_text_utf8(w.domain, w.shoot, 0, buffer, 64, &length);
    HTN_CHECK(effect.op == HTN_EFFECT_SUBTRACT && effect.has_default == 1 && effect.default_value.u.i == 10
              && std::strcmp(buffer, "x - 1 (default 10)") == 0);
}

HTN_TEST(Capi_ConstraintTexts_NameOriginAndCondition) {
    ReportWorld w;
    char name[16];
    char origin[64];
    char condition[32];
    int32_t length = 0;
    htn_constraint_name_utf8(w.domain, w.gate, name, 16, &length);
    htn_constraint_origin_utf8(w.domain, w.gate, origin, 64, &length);
    htn_constraint_condition_text_utf8(w.domain, w.is_bob, 0, condition, 32, &length);
    HTN_CHECK(std::strcmp(name, "Gate") == 0 && std::strcmp(origin, "lambda at Domain.cs:42") == 0
              && std::strcmp(condition, "Name = \"Bob\"") == 0);
}

HTN_TEST(Capi_EffectSetInfo_ClassCallback_HasItsTypeAndOrigin) {
    ReportWorld w;
    htn_group_info info{};
    htn_effect_set_info(w.domain, w.gate_effect, &info);
    char origin[64];
    int32_t length = 0;
    htn_effect_set_origin_utf8(w.domain, w.gate_effect, origin, 64, &length);
    HTN_CHECK(info.opaque == 1 && info.type == HTN_EFFECT_TYPE_PLAN_ONLY && info.origin_kind == HTN_LOGIC_CLASS
              && std::strcmp(origin, "class Game.GateEffect") == 0);
}

HTN_TEST(Capi_InternStringAfterFreezing_IsFrozen) {
    StringWorld w;
    int32_t id = -1;
    HTN_CHECK(htn_builder_intern_string(w.builder, "late", &id) == HTN_ERR_FROZEN);
}

// ABI 4: building, problems, stable IDs, domain queries, validation and include.

HTN_TEST(Capi_BuildWithProblems_ListsEveryProblemInOrder) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    int32_t attack = -1, again = -1, fire = -1;
    htn_builder_compound(builder, "Attack", nullptr, &attack);
    htn_builder_method(builder, attack, "Fire", nullptr, &fire);
    htn_builder_call(builder, fire, "Defend");
    htn_builder_condition_named(builder, fire, "Ready");
    htn_builder_compound(builder, "Attack", nullptr, &again);
    htn_domain* domain = nullptr;
    const int32_t status = htn_builder_build(builder, &domain);
    std::vector<std::string> problems;
    for (int32_t i = 0; i < htn_builder_problem_count(builder); ++i) {
        problems.push_back(
            text([&](char* b, int32_t c, int32_t* l) { return htn_builder_problem_utf8(builder, i, b, c, l); }));
    }
    HTN_CHECK(status == HTN_ERR_DEFINITION && domain == nullptr
              && problems
                     == (std::vector<std::string>{"Compound ID 'attack' is declared twice",
                                                  "Method 'attack.fire' calls unknown compound 'Defend'",
                                                  "Method 'attack.fire' references unknown constraint 'Ready'"}));
    htn_builder_destroy(builder);
}

HTN_TEST(Capi_BuilderCreate_BlankName_ReturnsNull) { HTN_CHECK(htn_builder_create(" \t", nullptr) == nullptr); }

HTN_TEST(Capi_BlankUsePrimitive_IsArgumentNamingTheParameter) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    int32_t compound = -1, method = -1;
    htn_builder_compound(builder, "Attack", nullptr, &compound);
    htn_builder_method(builder, compound, "Fire", nullptr, &method);
    const int32_t status = htn_builder_use_primitive(builder, method, "  ");
    htn_error error{};
    htn_builder_last_error(builder, &error);
    HTN_CHECK(status == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_NAME_OR_ID
              && text([&](char* b, int32_t c, int32_t* l) { return htn_builder_last_error_message(builder, b, c, l); })
                     == "Name must not be blank");
    htn_builder_destroy(builder);
}

HTN_TEST(Capi_SecondDo_IsInvalidOperationWithTheCoreMessage) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    int32_t compound = -1, method = -1, aim = -1;
    htn_builder_compound(builder, "Attack", nullptr, &compound);
    htn_builder_method(builder, compound, "Fire", nullptr, &method);
    htn_builder_action(builder, method, "Aim", nullptr, &aim);
    htn_builder_do(builder, aim, "demo.aim");
    HTN_CHECK(htn_builder_do(builder, aim, "demo.other") == HTN_ERR_INVALID_OPERATION
              && text([&](char* b, int32_t c, int32_t* l) { return htn_builder_last_error_message(builder, b, c, l); })
                     == "Primitive 'Aim' already has an action");
    htn_builder_destroy(builder);
}

HTN_TEST(Capi_RegisterDifferentConstraintUnderATakenName_IsABuildProblem) {
    htn_builder* builder = htn_builder_create("D", nullptr);
    int32_t a = -1, first = -1, second = -1, first_id = -1, second_id = -1;
    htn_builder_intern_key(builder, "a", &a);
    const htn_condition one = {a, HTN_COND_EQUAL, int_value(1)};
    const htn_condition two = {a, HTN_COND_EQUAL, int_value(2)};
    htn_builder_new_constraint(builder, "Ready", &one, 1, &first);
    htn_builder_new_constraint(builder, "Ready", &two, 1, &second);
    htn_builder_register_constraint(builder, first, &first_id);
    htn_builder_register_constraint(builder, second, &second_id);
    htn_domain* domain = nullptr;
    HTN_CHECK(first_id == 0 && second_id == 0 && htn_builder_build(builder, &domain) == HTN_ERR_DEFINITION
              && text([&](char* b, int32_t c, int32_t* l) { return htn_builder_problem_utf8(builder, 0, b, c, l); })
                     == "Two different constraints named 'Ready'");
    htn_builder_destroy(builder);
}

HTN_TEST(Capi_StableIdFromName_DerivesTheSegmentOrCopiesTheMessage) {
    const std::string id =
        text([](char* b, int32_t c, int32_t* l) { return htn_stable_id_from_name("J\xC3\xA1 tem A e B", b, c, l); });
    char buffer[128];
    int32_t length = 0;
    const int32_t status = htn_stable_id_from_name("2nd try", buffer, 128, &length);
    HTN_CHECK(id == "ja_tem_a_e_b" && status == HTN_ERR_ARGUMENT
              && std::strcmp(buffer, "Cannot derive a stable ID from the name '2nd try'") == 0);
}

HTN_TEST(Capi_StableIdQualify_InvalidId_NamesTheArgument) {
    char buffer[128];
    int32_t length = 0;
    int32_t argument = -1;
    const int32_t status = htn_stable_id_qualify("combat", "Attack", buffer, 128, &length, &argument);
    HTN_CHECK(status == HTN_ERR_ARGUMENT && argument == HTN_ARG_ID
              && std::strcmp(buffer, "Invalid ID 'Attack': expected a task ID or a method ID") == 0);
}

HTN_TEST(Capi_DomainQueries_DescribeTheFixture) {
    KeyDoor d(nullptr, nullptr, nullptr);
    int32_t prepare = -1;
    htn_domain_find_method(d.domain, "escape.prepare_and_exit", &prepare);
    htn_method_summary method{};
    htn_method_info(d.domain, prepare, &method);
    htn_task_ref first{};
    htn_method_subtask(d.domain, prepare, 0, &first);
    htn_task_ref last{};
    htn_method_subtask(d.domain, prepare, 2, &last);
    htn_compound_summary escape{};
    htn_compound_info(d.domain, method.compound, &escape);
    htn_primitive_summary goal{};
    htn_primitive_info(d.domain, last.index, &goal);
    HTN_CHECK(htn_domain_compound_count(d.domain) == 3 && htn_domain_method_count(d.domain) == 6
              && htn_domain_primitive_count(d.domain) == 5 && method.subtask_count == 3 && method.invariant_count == 0
              && first.kind == HTN_TASK_COMPOUND && last.kind == HTN_TASK_PRIMITIVE && escape.method_count == 2
              && goal.has_action == 1 && goal.precondition_count == 1 && goal.effect_set_count == 1
              && text([&](char* b, int32_t c, int32_t* l) {
                     return htn_primitive_action_id_utf8(d.domain, last.index, b, c, l);
                 }) == "demo.go_to_goal"
              && text([&](char* b, int32_t c, int32_t* l) { return htn_domain_id_utf8(d.domain, b, c, l); })
                     == "key_door");
}

HTN_TEST(Capi_DomainKeysAndStrings_ReadBack) {
    StringWorld w;
    int32_t gold = -1;
    HTN_CHECK(htn_domain_key_count(w.domain) == 2 && htn_domain_find_key(w.domain, "gold", &gold) == 1 && gold == 1
              && htn_domain_string_count(w.domain) == 1 && text([&](char* b, int32_t c, int32_t* l) {
                                                               return htn_domain_key_utf8(w.domain, 0, b, c, l);
                                                           }) == "name"
              && text([&](char* b, int32_t c, int32_t* l) { return htn_domain_string_utf8(w.domain, 0, b, c, l); })
                     == "guard");
}

namespace {

// Validates with a catalog of `ids` (NUL-separated, `count` of them; nullptr for none); "Severity code id: message"
// lines.
std::vector<std::string> validated(const htn_domain* domain, const char* ids, int32_t count) {
    htn_report* report = nullptr;
    htn_domain_validate(domain, ids, count, &report);
    std::vector<std::string> lines;
    static const char* const kSeverities[] = {"Error", "Warning", "Info"};
    for (int32_t i = 0; i < htn_report_count(report); ++i) {
        htn_issue issue{};
        htn_report_issue(report, i, &issue);
        lines.push_back(
            std::string(kSeverities[issue.severity]) + " "
            + text([&](char* b, int32_t c, int32_t* l) { return htn_report_code_utf8(report, i, b, c, l); }) + " "
            + text([&](char* b, int32_t c, int32_t* l) { return htn_report_element_id_utf8(report, i, b, c, l); })
            + ": " + text([&](char* b, int32_t c, int32_t* l) { return htn_report_message_utf8(report, i, b, c, l); }));
    }
    htn_report_destroy(report);
    return lines;
}

}  // namespace

HTN_TEST(Capi_Validate_WithACatalog_ReportsUnregisteredActionsAndInfos) {
    KeyDoor d(nullptr, nullptr, nullptr);
    const char ids[] = "demo.go_to_key\0demo.pickup_key\0demo.go_to_door\0demo.open_door";
    HTN_CHECK(
        validated(d.domain, ids, 4)
        == (std::vector<std::string>{
            "Error unregistered-action go_to_goal: Primitive 'go_to_goal' uses action 'demo.go_to_goal', which is "
            "not registered.",
            "Info method-without-subtasks ensure_has_key.already_has_key: Method "
            "'ensure_has_key.already_has_key' has no subtasks (intentional for an already-satisfied case such as "
            "already_has_key).",
            "Info method-without-subtasks ensure_door_open.already_open: Method 'ensure_door_open.already_open' "
            "has no subtasks (intentional for an already-satisfied case such as already_has_key)."}));
}

HTN_TEST(Capi_Validate_WithoutACatalog_SkipsTheActionRule) {
    KeyDoor d(nullptr, nullptr, nullptr);
    HTN_CHECK(validated(d.domain, nullptr, 0).size() == 2);
}

HTN_TEST(Capi_Include_ClonesTheDomainUnderItsId) {
    KeyDoor d(nullptr, nullptr, nullptr);
    htn_builder* builder = htn_builder_create("Host", nullptr);
    htn_builder_include(builder, d.domain);
    int32_t live = -1, method = -1;
    htn_builder_compound(builder, "Live", nullptr, &live);
    htn_builder_method(builder, live, "Escape", nullptr, &method);
    htn_builder_call(builder, method, "key_door/escape");
    htn_domain* host = finish(builder);
    int32_t escape = -1;
    int32_t key = -1;
    HTN_CHECK(host != nullptr && htn_domain_find_compound(host, "key_door/escape", &escape) == 1
              && htn_domain_find_key(host, "has_key", &key) == 1
              && text([&](char* b, int32_t c, int32_t* l) { return htn_compound_name_utf8(host, escape, b, c, l); })
                     == "Key Door/escape");
    htn_domain_destroy(host);
}

HTN_TEST(Capi_StateFindKey_ByName_ReturnsTheId) {
    StringWorld w;
    int32_t gold = -1;
    int32_t missing = -1;
    HTN_CHECK(htn_state_find_key(w.state, "gold", &gold) == 1 && gold == w.gold
              && htn_state_find_key(w.state, "silver", &missing) == 0);
}
