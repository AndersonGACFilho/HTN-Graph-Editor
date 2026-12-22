// Native-only benchmark: builds the key-door domain through the C ABI and times htn_plan.
#include "htnspike.h"

#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>
#include <vector>

namespace {

struct BoolCheck { // same layout as the C# BoolCheck
    int32_t count;
    int32_t keys[3];
    int32_t expected[3];
    int32_t pad;
    int64_t calls;
};

int CheckBools(const htn_state* state, void* user) {
    auto* c = static_cast<BoolCheck*>(user);
    ++c->calls;
    for (int32_t i = 0; i < c->count; ++i) {
        int32_t v;
        if (!htn_state_get_bool(state, c->keys[i], &v) || v != c->expected[i]) {
            return 0;
        }
    }
    return 1;
}

htn_value B(bool b) { htn_value v{}; v.kind = HTN_BOOL; v.u.i = b ? 1 : 0; return v; }

struct Built {
    htn_domain* domain;
    htn_state* state;
    int32_t root;
    std::vector<std::string> names;
    std::vector<BoolCheck*> checks;
};

// mode 0: data conditions; 1: acquire_key precondition is a callback; 2: every method precondition is a callback.
Built Build(int mode) {
    Built b{};
    htn_domain* d = htn_domain_create();
    b.domain = d;
    const int32_t has_key = htn_intern_key(d, "has_key"), at_key = htn_intern_key(d, "at_key"),
                  at_door = htn_intern_key(d, "at_door"), door_open = htn_intern_key(d, "door_open"),
                  done = htn_intern_key(d, "done");
    auto prim = [&](const char* id, std::vector<std::pair<int32_t, bool>> pre, std::vector<std::pair<int32_t, bool>> eff) {
        const int32_t t = htn_add_primitive(d, id);
        for (auto& p : pre) htn_primitive_add_condition(d, t, p.first, HTN_EQ, B(p.second));
        for (auto& e : eff) htn_primitive_add_effect(d, t, e.first, HTN_SET, B(e.second));
        return t;
    };
    const int32_t go_to_key = prim("go_to_key", {{has_key, false}}, {{at_key, true}, {at_door, false}});
    const int32_t pickup_key = prim("pickup_key", {{at_key, true}, {has_key, false}}, {{has_key, true}});
    const int32_t go_to_door = prim("go_to_door", {{has_key, true}, {door_open, false}}, {{at_door, true}, {at_key, false}});
    const int32_t open_door = prim("open_door", {{at_door, true}, {has_key, true}, {door_open, false}}, {{door_open, true}});
    const int32_t go_to_goal = prim("go_to_goal", {{door_open, true}, {done, false}}, {{done, true}, {at_door, false}});
    const int32_t escape = htn_add_compound(d, "escape");
    const int32_t ensure_has_key = htn_add_compound(d, "ensure_has_key");
    const int32_t ensure_door_open = htn_add_compound(d, "ensure_door_open");
    auto method = [&](int32_t compound, const char* id, std::vector<std::pair<int32_t, bool>> pre, std::vector<int32_t> subs) {
        const int32_t m = htn_add_method(d, compound, id);
        const bool callback = mode == 2 || (mode == 1 && std::strcmp(id, "ensure_has_key.acquire_key") == 0);
        if (callback) {
            auto* c = new BoolCheck{};
            c->count = static_cast<int32_t>(pre.size());
            for (size_t i = 0; i < pre.size(); ++i) { c->keys[i] = pre[i].first; c->expected[i] = pre[i].second ? 1 : 0; }
            b.checks.push_back(c);
            htn_method_add_callback_condition(d, m, &CheckBools, c);
        } else {
            for (auto& p : pre) htn_method_add_condition(d, m, p.first, HTN_EQ, B(p.second));
        }
        for (int32_t s : subs) htn_method_add_subtask(d, m, s);
    };
    method(escape, "escape.exit_through_open_door", {{done, false}, {door_open, true}}, {go_to_goal});
    method(escape, "escape.prepare_and_exit", {{done, false}, {door_open, false}}, {ensure_has_key, ensure_door_open, go_to_goal});
    method(ensure_has_key, "ensure_has_key.already_has_key", {{has_key, true}}, {});
    method(ensure_has_key, "ensure_has_key.acquire_key", {{has_key, false}}, {go_to_key, pickup_key});
    method(ensure_door_open, "ensure_door_open.already_open", {{door_open, true}}, {});
    method(ensure_door_open, "ensure_door_open.open_door", {{door_open, false}, {has_key, true}}, {go_to_door, open_door});
    b.names = {"go_to_key", "pickup_key", "go_to_door", "open_door", "go_to_goal", "escape", "ensure_has_key", "ensure_door_open"};
    b.root = escape;
    b.state = htn_state_create(d);
    for (int32_t k : {has_key, at_key, at_door, door_open, done}) htn_state_set(b.state, k, B(false));
    return b;
}

int64_t TotalCalls(const Built& b) {
    int64_t n = 0;
    for (auto* c : b.checks) n += c->calls;
    return n;
}

} // namespace

int main(int argc, char** argv) {
    const long iterations = argc > 1 ? std::atol(argv[1]) : 2000000;
    const char* labels[] = {"data", "callback-one", "callback-all"};
    for (int mode = 0; mode < 3; ++mode) {
        Built b = Build(mode);
        htn_planner* p = htn_planner_create(b.domain, 64);
        int32_t out[32];
        int32_t count = 0;
        const int32_t status = htn_plan(p, b.state, &b.root, 1, out, 32, &count);
        std::printf("[%s] status=%d plan=", labels[mode], status);
        for (int32_t i = 0; i < count; ++i) std::printf("%s%s", i ? "," : "", b.names[out[i]].c_str());
        std::printf("\n");
        for (long i = 0; i < iterations / 10; ++i) htn_plan(p, b.state, &b.root, 1, out, 32, &count);
        const int64_t callsBefore = TotalCalls(b);
        double best = 1e30;
        for (int rep = 0; rep < 5; ++rep) {
            const auto t0 = std::chrono::steady_clock::now();
            int64_t sink = 0;
            for (long i = 0; i < iterations; ++i) {
                htn_plan(p, b.state, &b.root, 1, out, 32, &count);
                sink += out[count - 1];
            }
            const auto t1 = std::chrono::steady_clock::now();
            const double ns = std::chrono::duration<double, std::nano>(t1 - t0).count() / iterations;
            if (ns < best) best = ns;
            if (sink == 42) std::printf("!");
        }
        const double callsPerPlan = static_cast<double>(TotalCalls(b) - callsBefore) / (5.0 * iterations);
        std::printf("[%s] native ns/plan (best of 5 x %ld): %.1f  callbacks/plan: %.2f\n", labels[mode], iterations, best, callsPerPlan);
        htn_planner_destroy(p);
        htn_state_destroy(b.state);
        htn_domain_destroy(b.domain);
        for (auto* c : b.checks) delete c;
    }
    return 0;
}
