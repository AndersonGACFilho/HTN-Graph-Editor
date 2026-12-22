// The C ABI: conformance fixture 01-key-door-single-plan (the domain and the expected plan are
// transcribed from conformance/fixtures/01-key-door-single-plan.json; a fixture loader belongs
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

// The key-door domain of fixture 01; `gate` names a method whose preconditions become one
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
            for (const Fact& f : p.pre) {
                const htn_value v = bool_value(f.value);
                htn_primitive_add_condition(domain, task, keys[f.key], HTN_COND_EQUAL, &v);
            }
            for (const Fact& f : p.eff) {
                const htn_value v = bool_value(f.value);
                htn_primitive_add_effect(domain, task, keys[f.key], HTN_EFFECT_SET, &v, nullptr);
            }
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
            if (gate != nullptr && std::strcmp(gate, m.id) == 0) {
                htn_method_add_callback(domain, method, check, user);
            } else {
                for (const Fact& f : m.pre) {
                    const htn_value v = bool_value(f.value);
                    htn_method_add_condition(domain, method, keys[f.key], HTN_COND_EQUAL, &v);
                }
            }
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
    htn_value one{};
    one.kind = HTN_KIND_INT;
    one.u.i = 1;
    htn_primitive_add_effect(domain, earn, gold, HTN_EFFECT_ADD, &one, nullptr);
    htn_state* state = htn_state_create(domain);
    htn_planner* planner = htn_planner_create(domain, 64);
    const int32_t status = htn_plan(planner, state, &earn, 1, nullptr);
    htn_error error{};
    htn_planner_last_error(planner, &error);
    HTN_CHECK(status == HTN_ERR_MISSING_KEY && error.key == gold && error.op == HTN_EFFECT_ADD
              && error.element == earn);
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
    htn_method_add_callback(domain, method, &plans_again, nullptr);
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

HTN_TEST(Capi_MultiplyEffectInAPlan_WritesTheProduct) {
    htn_domain* domain = htn_domain_create();
    int32_t gold = -1, triple = -1;
    htn_domain_intern_key(domain, "gold", &gold);
    htn_domain_add_primitive(domain, "triple", &triple);
    const htn_value three = int_value(3);
    const htn_value two = int_value(2);
    const int32_t added = htn_primitive_add_effect(domain, triple, gold, HTN_EFFECT_MULTIPLY, &three, &two);
    htn_state* state = htn_state_create(domain);
    htn_planner* planner = htn_planner_create(domain, 64);
    const int32_t status = htn_plan(planner, state, &triple, 1, nullptr);
    HTN_CHECK(added == HTN_OK && status == HTN_OK && htn_planner_planned_roots(planner) == 1);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_PlannerOverflow_ReportsTheCoreMessage) {
    htn_domain* domain = htn_domain_create();
    int32_t gold = -1, earn = -1;
    htn_domain_intern_key(domain, "gold", &gold);
    htn_domain_add_primitive(domain, "earn", &earn);
    const htn_value two = int_value(2);
    htn_primitive_add_effect(domain, earn, gold, HTN_EFFECT_POWER, &two, nullptr);
    htn_state* state = htn_state_create(domain);
    const htn_value big = int_value(INT64_MAX);
    htn_state_set(state, gold, &big);
    htn_planner* planner = htn_planner_create(domain, 64);
    const int32_t status = htn_plan(planner, state, &earn, 1, nullptr);
    char buffer[128];
    int32_t length = 0;
    htn_planner_last_error_message(planner, buffer, 128, &length);
    HTN_CHECK(status == HTN_ERR_OVERFLOW
              && std::strcmp(buffer, "Operator '**' overflows a 64-bit integer: 9223372036854775807 ** 2.") == 0);
    htn_planner_destroy(planner);
    htn_state_destroy(state);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_EffectOperatorOutsideTheEnum_IsArgument) {
    htn_domain* domain = htn_domain_create();
    int32_t gold = -1, earn = -1;
    htn_domain_intern_key(domain, "gold", &gold);
    htn_domain_add_primitive(domain, "earn", &earn);
    const htn_value one = int_value(1);
    HTN_CHECK(htn_primitive_add_effect(domain, earn, gold, HTN_EFFECT_NOT + 1, &one, nullptr) == HTN_ERR_ARGUMENT);
    htn_domain_destroy(domain);
}

HTN_TEST(Capi_InternStringAfterFreezing_IsFrozen) {
    StringWorld w;
    int32_t id = -1;
    HTN_CHECK(htn_domain_intern_string(w.domain, "late", &id) == HTN_ERR_FROZEN);
}
