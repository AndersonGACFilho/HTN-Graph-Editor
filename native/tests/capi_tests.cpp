// The C ABI: conformance fixture 01-key-door-single-plan (the domain and the expected plan are
// transcribed from conformance/fixtures/01-key-door-single-plan.json, every precondition list a
// constraint and every effect list an effect set referenced by its task; a fixture loader belongs
// to the native conformance runner), then values, strings, trials and error messages.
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

// Adds a constraint `name` of `facts` (each `key = value`) and returns its id.
int32_t facts_constraint(htn_domain* domain, std::map<std::string, int32_t>& keys, const std::string& name,
                         const std::vector<Fact>& facts) {
    std::vector<htn_condition> conditions;
    for (const Fact& f : facts) {
        conditions.push_back(htn_condition{keys[f.key], HTN_COND_EQUAL, bool_value(f.value)});
    }
    int32_t id = -1;
    htn_domain_add_constraint(domain, name.c_str(), conditions.data(), static_cast<int32_t>(conditions.size()), &id);
    return id;
}

// The key-door domain of fixture 01; `gate` names a method whose precondition constraint is one
// free-logic callback instead of data conditions (nullptr for none).
struct KeyDoor {
    htn_domain* domain = htn_domain_create();
    std::map<std::string, int32_t> keys;
    std::map<std::string, int32_t> tasks;
    std::map<std::string, int32_t> methods;
    std::vector<std::string> task_names;
    std::vector<std::string> method_names;
    int32_t root = -1;

    KeyDoor(const char* gate, htn_check_fn check, void* user) {
        for (const char* key : {"has_key", "at_key", "at_door", "door_open", "done"}) {
            htn_domain_intern_key(domain, key, &keys[key]);
        }
        const std::vector<PrimitiveSpec> primitives = {
            {"go_to_key", {{"has_key", false}}, {{"at_key", true}, {"at_door", false}}},
            {"pickup_key", {{"at_key", true}, {"has_key", false}}, {{"has_key", true}}},
            {"go_to_door", {{"has_key", true}, {"door_open", false}}, {{"at_door", true}, {"at_key", false}}},
            {"open_door", {{"at_door", true}, {"has_key", true}, {"door_open", false}}, {{"door_open", true}}},
            {"go_to_goal", {{"door_open", true}, {"done", false}}, {{"done", true}, {"at_door", false}}},
        };
        for (const PrimitiveSpec& p : primitives) {
            int32_t task = -1;
            htn_domain_add_primitive(domain, p.id, &task);
            name_task(p.id, task);
            htn_primitive_add_constraint(domain, task,
                                         facts_constraint(domain, keys, std::string(p.id) + " pre", p.pre));
            std::vector<htn_effect> effects;
            for (const Fact& f : p.eff) {
                htn_effect e{};
                e.key = keys[f.key];
                e.op = HTN_EFFECT_SET;
                e.operand = bool_value(f.value);
                effects.push_back(e);
            }
            int32_t set = -1;
            htn_domain_add_effect_set(domain, (std::string(p.id) + " eff").c_str(), HTN_EFFECT_TYPE_PLAN_ONLY,
                                      effects.data(), static_cast<int32_t>(effects.size()), &set);
            htn_primitive_add_effect_set(domain, task, set);
        }
        for (const char* id : {"escape", "ensure_has_key", "ensure_door_open"}) {
            int32_t task = -1;
            htn_domain_add_compound(domain, id, &task);
            name_task(id, task);
        }
        root = tasks["escape"];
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
        for (const MethodSpec& m : specs) {
            int32_t method = -1;
            htn_domain_add_method(domain, tasks[m.compound], m.id, &method);
            methods[m.id] = method;
            method_names.resize(static_cast<std::size_t>(method) + 1);
            method_names[static_cast<std::size_t>(method)] = m.id;
            int32_t pre = -1;
            if (gate != nullptr && std::strcmp(gate, m.id) == 0) {
                htn_domain_add_constraint_callback(domain, (std::string(m.id) + " pre").c_str(), HTN_LOGIC_LAMBDA,
                                                   "capi_tests.cpp", 1, check, user, &pre);
            } else {
                pre = facts_constraint(domain, keys, std::string(m.id) + " pre", m.pre);
            }
            htn_method_add_constraint(domain, method, pre);
            for (const char* sub : m.subtasks) {
                htn_method_add_subtask(domain, method, tasks[sub]);
            }
        }
    }

    ~KeyDoor() { htn_domain_destroy(domain); }

    void name_task(const char* id, int32_t task) {
        tasks[id] = task;
        task_names.resize(static_cast<std::size_t>(task) + 1);
        task_names[static_cast<std::size_t>(task)] = id;
    }

    htn_state* initial_state() {
        htn_state* state = htn_state_create(domain);
        for (const auto& entry : keys) {
            const htn_value v = bool_value(false);
            htn_state_set(state, entry.second, &v);
        }
        return state;
    }

    // Plans from the fixture's initial state; returns the status and fills task names and records.
    int32_t plan(std::vector<std::string>& plan_names, std::vector<std::string>& record_text, void* context) {
        htn_state* state = initial_state();
        htn_planner* planner = htn_planner_create(domain, 64);
        const int32_t status = htn_plan(planner, state, &root, 1, context);
        int32_t ids[16];
        int32_t count = 0;
        htn_planner_tasks(planner, ids, 16, &count);
        for (int32_t i = 0; i < count; ++i) {
            plan_names.push_back(task_names[static_cast<std::size_t>(ids[i])]);
        }
        htn_record records[16];
        htn_planner_records(planner, records, 16, &count);
        for (int32_t i = 0; i < count; ++i) {
            const htn_record& r = records[i];
            record_text.push_back(method_names[static_cast<std::size_t>(r.method)] + " "
                                  + task_names[static_cast<std::size_t>(r.compound)] + " [" + std::to_string(r.start)
                                  + "," + std::to_string(r.end) + ") depth " + std::to_string(r.depth));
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
    int32_t root;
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
    htn_planner* planner = htn_planner_create(d.domain, 64);
    const int32_t status = htn_plan(planner, state, &d.root, 1, nullptr);
    htn_error error{};
    htn_planner_last_error(planner, &error);
    HTN_CHECK(status == HTN_ERR_CALLBACK && error.a == -3 && error.element == d.methods["ensure_has_key.acquire_key"]);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
}

HTN_TEST(Capi_SmallBuffer_ReturnsCapacityAndTheNeededCount) {
    KeyDoor d(nullptr, nullptr, nullptr);
    htn_state* state = d.initial_state();
    htn_planner* planner = htn_planner_create(d.domain, 64);
    htn_plan(planner, state, &d.root, 1, nullptr);
    int32_t ids[2];
    int32_t count = 0;
    const int32_t status = htn_planner_tasks(planner, ids, 2, &count);
    HTN_CHECK(status == HTN_ERR_CAPACITY && count == 5);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
}

HTN_TEST(Capi_AddOnMissingKey_ReportsMissingKeyWithKeyAndOperator) {
    htn_domain* domain = htn_domain_create();
    int32_t gold = -1, earn = -1;
    htn_domain_intern_key(domain, "gold", &gold);
    htn_domain_add_primitive(domain, "earn", &earn);
    htn_effect add{};
    add.key = gold;
    add.op = HTN_EFFECT_ADD;
    add.operand.kind = HTN_KIND_INT;
    add.operand.u.i = 1;
    int32_t set = -1;
    htn_domain_add_effect_set(domain, "Earn", HTN_EFFECT_TYPE_PLAN_ONLY, &add, 1, &set);
    htn_primitive_add_effect_set(domain, earn, set);
    htn_state* state = htn_state_create(domain);
    htn_planner* planner = htn_planner_create(domain, 64);
    const int32_t status = htn_plan(planner, state, &earn, 1, nullptr);
    htn_error error{};
    htn_planner_last_error(planner, &error);
    HTN_CHECK(status == HTN_ERR_MISSING_KEY && error.key == gold && error.op == HTN_EFFECT_ADD && error.element == earn
              && error.group == set && error.group_kind == HTN_GROUP_EFFECT_SET);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_AddAfterPlannerCreated_IsFrozen) {
    htn_domain* domain = htn_domain_create();
    htn_planner* planner = htn_planner_create(domain, 64);
    int32_t task = -1;
    HTN_CHECK(htn_domain_add_primitive(domain, "late", &task) == HTN_ERR_FROZEN);
    htn_planner_destroy(planner);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_DepthLimitOutOfRange_CreatesNoPlanner) {
    htn_domain* domain = htn_domain_create();
    HTN_CHECK(htn_planner_create(domain, 1025) == nullptr);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_PlanFromInsideACallback_IsReentrant) {
    htn_domain* domain = htn_domain_create();
    int32_t root = -1, method = -1;
    htn_domain_add_compound(domain, "r", &root);
    htn_domain_add_method(domain, root, "r.m", &method);
    int32_t again = -1;
    htn_domain_add_constraint_callback(domain, "Again", HTN_LOGIC_LAMBDA, "", 0, &plans_again, nullptr, &again);
    htn_method_add_constraint(domain, method, again);
    htn_state* state = htn_state_create(domain);
    htn_planner* planner = htn_planner_create(domain, 64);
    Reentry reentry{planner, state, root, HTN_OK};
    htn_plan(planner, state, &root, 1, &reentry);
    HTN_CHECK(reentry.inner_status == HTN_ERR_REENTRANT);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_StateGetOnMissingKey_ReturnsZero) {
    htn_domain* domain = htn_domain_create();
    int32_t key = -1;
    htn_domain_intern_key(domain, "k", &key);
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
    htn_domain* domain = htn_domain_create();
    htn_state* state = nullptr;
    int32_t name = -1;
    int32_t gold = -1;
    int32_t guard = -1;

    StringWorld() {
        htn_domain_intern_key(domain, "name", &name);
        htn_domain_intern_key(domain, "gold", &gold);
        htn_domain_intern_string(domain, "guard", &guard);
        state = htn_state_create(domain);
    }

    ~StringWorld() {
        htn_state_destroy(state);
        htn_domain_destroy(domain);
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

// A domain with key "gold" and one primitive "earn" whose only effect set holds `effect`.
struct EarnWorld {
    htn_domain* domain = htn_domain_create();
    int32_t gold = -1;
    int32_t earn = -1;
    int32_t added = HTN_OK;

    explicit EarnWorld(htn_effect effect) {
        htn_domain_intern_key(domain, "gold", &gold);
        htn_domain_add_primitive(domain, "earn", &earn);
        effect.key = gold;
        int32_t set = -1;
        added = htn_domain_add_effect_set(domain, "Earn", HTN_EFFECT_TYPE_PLAN_ONLY, &effect, 1, &set);
        if (added == HTN_OK) {
            htn_primitive_add_effect_set(domain, earn, set);
        }
    }

    ~EarnWorld() { htn_domain_destroy(domain); }

    std::string domain_message() const {
        char buffer[256];
        int32_t length = 0;
        htn_domain_last_error_message(domain, buffer, 256, &length);
        return std::string(buffer, static_cast<std::size_t>(length));
    }
};

}  // namespace

HTN_TEST(Capi_MultiplyEffectInAPlan_WritesTheProduct) {
    EarnWorld w(with_default(make_effect(0, HTN_EFFECT_MULTIPLY, int_value(3)), int_value(2)));
    htn_state* state = htn_state_create(w.domain);
    htn_planner* planner = htn_planner_create(w.domain, 64);
    const int32_t status = htn_plan(planner, state, &w.earn, 1, nullptr);
    HTN_CHECK(w.added == HTN_OK && status == HTN_OK && htn_planner_planned_roots(planner) == 1);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
}

HTN_TEST(Capi_PlannerOverflow_ReportsTheCoreMessage) {
    EarnWorld w(make_effect(0, HTN_EFFECT_POWER, int_value(2)));
    htn_state* state = htn_state_create(w.domain);
    const htn_value big = int_value(INT64_MAX);
    htn_state_set(state, w.gold, &big);
    htn_planner* planner = htn_planner_create(w.domain, 64);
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
    htn_domain_last_error(w.domain, &error);
    HTN_CHECK(w.added == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_OPERATOR && error.op == HTN_EFFECT_NOT + 1
              && error.op_kind == HTN_OP_EFFECT && w.domain_message() == "Invalid effect operator");
}

HTN_TEST(Capi_DivideByZeroEffect_IsRejectedWithTheCoreMessage) {
    EarnWorld w(make_effect(0, HTN_EFFECT_DIVIDE, int_value(0)));
    htn_error error{};
    htn_domain_last_error(w.domain, &error);
    HTN_CHECK(w.added == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_VALUE
              && w.domain_message() == "Operator '/' on key 'gold' would divide by zero."
              && htn_domain_effect_set_count(w.domain) == 0);
}

HTN_TEST(Capi_EffectWithMalformedDefault_IsArgumentAboutTheDefault) {
    htn_effect effect = with_default(make_effect(0, HTN_EFFECT_ADD, int_value(1)), int_value(0));
    effect.default_value.kind = 7;
    EarnWorld w(effect);
    htn_error error{};
    htn_domain_last_error(w.domain, &error);
    HTN_CHECK(w.added == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_DEFAULT);
}

namespace {

// A frozen domain: keys x (0), y (1), Name (2); literal "Bob" (0); constraints A {x = 1, y = 2},
// B {x = 3}, Is Bob {Name = "Bob"}, and the callback constraint Gate (its answer in `answer`); effect
// sets Shoot {x - 1 (default 10), y = true} and Gate Effect (a callback writing y = 5); one state.
struct ReportWorld {
    htn_domain* domain = htn_domain_create();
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
        htn_domain_intern_key(domain, "x", &x);
        htn_domain_intern_key(domain, "y", &y);
        htn_domain_intern_key(domain, "Name", &name);
        htn_domain_intern_string(domain, "Bob", &bob);
        const htn_condition a_conditions[] = {{x, HTN_COND_EQUAL, int_value(1)}, {y, HTN_COND_EQUAL, int_value(2)}};
        htn_domain_add_constraint(domain, "A", a_conditions, 2, &a);
        const htn_condition b_condition = {x, HTN_COND_EQUAL, int_value(3)};
        htn_domain_add_constraint(domain, "B", &b_condition, 1, &b);
        const htn_condition bob_condition = {name, HTN_COND_EQUAL, string_value(bob)};
        htn_domain_add_constraint(domain, "Is Bob", &bob_condition, 1, &is_bob);
        htn_domain_add_constraint_callback(domain, "Gate", HTN_LOGIC_LAMBDA, "/src/Domain.cs", 42, &check, &answer,
                                           &gate);
        const htn_effect effects[] = {with_default(make_effect(x, HTN_EFFECT_SUBTRACT, int_value(1)), int_value(10)),
                                      make_effect(y, HTN_EFFECT_SET, bool_value(true))};
        htn_domain_add_effect_set(domain, "Shoot", HTN_EFFECT_TYPE_PLAN_AND_EXECUTE, effects, 2, &shoot);
        htn_domain_add_effect_set_callback(domain, "Gate Effect", HTN_EFFECT_TYPE_PLAN_ONLY, HTN_LOGIC_CLASS,
                                           "Game.GateEffect", 0, &write, this, &gate_effect);
        state = htn_state_create(domain);
    }

    ~ReportWorld() {
        htn_state_destroy(state);
        htn_domain_destroy(domain);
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
    htn_domain* domain = htn_domain_create();
    int32_t flag = -1, positive = -1;
    htn_domain_intern_key(domain, "Flag", &flag);
    const htn_condition condition = {flag, HTN_COND_GREATER, int_value(0)};
    htn_domain_add_constraint(domain, "Positive", &condition, 1, &positive);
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
    htn_domain* domain = htn_domain_create();
    int32_t first = -1, second = -1;
    htn_domain_add_constraint(domain, "Ready", nullptr, 0, &first);
    const int32_t status = htn_domain_add_constraint(domain, " Ready ", nullptr, 0, &second);
    htn_error error{};
    htn_domain_last_error(domain, &error);
    char buffer[64];
    int32_t length = 0;
    htn_domain_last_error_message(domain, buffer, 64, &length);
    HTN_CHECK(status == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_LIBRARY
              && std::strcmp(buffer, "Duplicate constraint name 'Ready'") == 0);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_AddConstraint_BuilderErrorBeforeBlankName_ReportsTheCondition) {
    htn_domain* domain = htn_domain_create();
    int32_t a = -1, id = -1;
    htn_domain_intern_key(domain, "a", &a);
    const htn_condition conditions[] = {{a, HTN_COND_GREATER, bool_value(true)}, {a, 77, int_value(1)}};
    const int32_t status = htn_domain_add_constraint(domain, " ", conditions, 2, &id);
    char buffer[128];
    int32_t length = 0;
    htn_domain_last_error_message(domain, buffer, 128, &length);
    HTN_CHECK(status == HTN_ERR_TYPE
              && std::strcmp(buffer, "Operator '>' requires a numeric expected value for key 'a'. Got Bool.") == 0);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_AddConstraintCallback_NegativeLine_IsArgumentWithTheLine) {
    htn_domain* domain = htn_domain_create();
    int32_t id = -1;
    const int32_t status = htn_domain_add_constraint_callback(domain, "Gate", HTN_LOGIC_LAMBDA, "Domain.cs", -3,
                                                              &always_false, nullptr, &id);
    htn_error error{};
    htn_domain_last_error(domain, &error);
    HTN_CHECK(status == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_SOURCE_LINE && error.a == -3);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_AddEffectSet_UndefinedType_IsArgumentWithTheType) {
    htn_domain* domain = htn_domain_create();
    int32_t id = -1;
    const int32_t status = htn_domain_add_effect_set(domain, "Shoot", 5, nullptr, 0, &id);
    htn_error error{};
    htn_domain_last_error(domain, &error);
    HTN_CHECK(status == HTN_ERR_ARGUMENT && error.argument == HTN_ARG_TYPE && error.a == 5);
    htn_domain_destroy(domain);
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
    HTN_CHECK(htn_domain_intern_string(w.domain, "late", &id) == HTN_ERR_FROZEN);
}
