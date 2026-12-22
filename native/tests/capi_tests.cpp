// Conformance fixture 01-key-door-single-plan through the C ABI. The domain and the expected
// plan are transcribed from conformance/fixtures/01-key-door-single-plan.json; a fixture
// loader belongs to the native conformance runner, not to this skeleton.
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
