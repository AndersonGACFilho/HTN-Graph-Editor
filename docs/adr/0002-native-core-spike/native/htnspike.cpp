// htnspike: minimal depth-first HTN planner mirroring the C# core semantics used by
// conformance fixture 01-key-door-single-plan. Standard library only, no engine types.
#include "htnspike.h"

#include <cmath>
#include <new>
#include <string>
#include <unordered_map>
#include <vector>

namespace {

constexpr int32_t kPrimitive = 0;
constexpr int32_t kCompound = 1;

struct Slot {
    bool present = false;
    htn_value value{};
};

struct Condition {
    int32_t key;
    int32_t op;
    htn_value expected;
};

struct Effect {
    int32_t key;
    int32_t op;
    htn_value operand;
};

struct Callback {
    htn_check_fn check;
    void* user;
};

struct Task {
    int32_t kind;
    std::string id;
    int32_t index; // into primitives or compounds
};

struct Primitive {
    std::vector<Condition> conditions;
    std::vector<Effect> effects;
};

struct Method {
    std::string id;
    std::vector<Condition> conditions;
    std::vector<Callback> callbacks;
    std::vector<int32_t> subtasks;
};

struct Compound {
    std::vector<int32_t> methods; // port order
};

bool IsNumber(const htn_value& v) { return v.kind == HTN_INT || v.kind == HTN_FLOAT; }

// Three-way order of numbers; 2 means unordered (NaN). Int vs Float compares exactly, as in C#.
int Order(const htn_value& a, const htn_value& b) {
    if (a.kind == HTN_INT && b.kind == HTN_INT) {
        return a.u.i < b.u.i ? -1 : (a.u.i > b.u.i ? 1 : 0);
    }
    if (a.kind == HTN_INT || b.kind == HTN_INT) {
        const bool leftInt = a.kind == HTN_INT;
        const int64_t i = leftInt ? a.u.i : b.u.i;
        const double f = leftInt ? b.u.f : a.u.f;
        int r;
        if (std::isnan(f)) {
            return 2;
        } else if (f >= 9223372036854775808.0) {
            r = -1;
        } else if (f < -9223372036854775808.0) {
            r = 1;
        } else {
            const double fl = std::floor(f);
            const int64_t fi = static_cast<int64_t>(fl);
            r = i < fi ? -1 : (i > fi ? 1 : (f > fl ? -1 : 0));
        }
        return leftInt ? r : -r;
    }
    const double x = a.u.f, y = b.u.f;
    return x < y ? -1 : (x > y ? 1 : (x == y ? 0 : 2));
}

bool AreEqual(const htn_value& a, const htn_value& b) {
    if (a.kind == HTN_BOOL || b.kind == HTN_BOOL) {
        return a.kind == b.kind && a.u.i == b.u.i;
    }
    return Order(a, b) == 0;
}

// Returns 1 satisfied, 0 not satisfied, HTN_ERR_VALUE for an ordering test on a non-number.
int Satisfied(const std::vector<Slot>& slots, const Condition& c) {
    if (c.key < 0 || static_cast<size_t>(c.key) >= slots.size() || !slots[c.key].present) {
        return 0; // a missing key fails a condition
    }
    const htn_value& v = slots[c.key].value;
    switch (c.op) {
        case HTN_EQ: return AreEqual(v, c.expected) ? 1 : 0;
        case HTN_NE: return AreEqual(v, c.expected) ? 0 : 1;
        default: break;
    }
    if (!IsNumber(v) || !IsNumber(c.expected)) {
        return HTN_ERR_VALUE;
    }
    const int o = Order(v, c.expected);
    switch (c.op) {
        case HTN_GT: return o == 1;
        case HTN_LT: return o == -1;
        case HTN_GE: return o == 1 || o == 0;
        case HTN_LE: return o == -1 || o == 0;
        default: return HTN_ERR_ARG;
    }
}

int AllSatisfied(const std::vector<Slot>& slots, const std::vector<Condition>& conditions) {
    for (const Condition& c : conditions) {
        const int r = Satisfied(slots, c);
        if (r != 1) {
            return r;
        }
    }
    return 1;
}

} // namespace

struct htn_domain {
    std::unordered_map<std::string, int32_t> keyIds;
    std::unordered_map<std::string, int32_t> taskIds;
    std::vector<Task> tasks;
    std::vector<Primitive> primitives;
    std::vector<Compound> compounds;
    std::vector<Method> methods;
};

struct htn_state {
    std::vector<Slot> slots; // indexed by interned key id
};

namespace {

struct UndoEntry {
    int32_t key;
    Slot previous;
};

int32_t Intern(std::unordered_map<std::string, int32_t>& map, const char* text, int32_t next) {
    auto it = map.find(text);
    if (it != map.end()) {
        return it->second;
    }
    map.emplace(text, next);
    return next;
}

} // namespace

struct htn_planner {
    const htn_domain* domain;
    int32_t maxDepth;
    htn_state work;                 // the one copy of the caller's state
    std::vector<UndoEntry> log;     // undo log; a trial is a checkpoint into it
    std::vector<int32_t> plan;      // primitive task ids
    std::vector<int32_t> feasible;  // stack of feasible-method frames

    void Write(int32_t key, const htn_value& value) {
        if (static_cast<size_t>(key) >= work.slots.size()) {
            work.slots.resize(key + 1);
        }
        log.push_back(UndoEntry{key, work.slots[key]});
        work.slots[key].present = true;
        work.slots[key].value = value;
    }

    void Rollback(size_t checkpoint) {
        while (log.size() > checkpoint) {
            const UndoEntry& e = log.back();
            work.slots[e.key] = e.previous;
            log.pop_back();
        }
    }

    int ApplyEffect(const Effect& e) {
        if (e.op == HTN_SET) {
            Write(e.key, e.operand);
            return HTN_OK;
        }
        if (static_cast<size_t>(e.key) >= work.slots.size() || !work.slots[e.key].present) {
            return HTN_ERR_VALUE; // arithmetic on a missing key without a default
        }
        const htn_value cur = work.slots[e.key].value;
        if (!IsNumber(cur) || !IsNumber(e.operand)) {
            return HTN_ERR_VALUE;
        }
        htn_value out{};
        const double sign = e.op == HTN_ADD ? 1.0 : -1.0;
        if (cur.kind == HTN_INT && e.operand.kind == HTN_INT) {
            out.kind = HTN_INT;
            out.u.i = e.op == HTN_ADD ? cur.u.i + e.operand.u.i : cur.u.i - e.operand.u.i;
        } else {
            const double a = cur.kind == HTN_INT ? static_cast<double>(cur.u.i) : cur.u.f;
            const double b = e.operand.kind == HTN_INT ? static_cast<double>(e.operand.u.i) : e.operand.u.f;
            out.kind = HTN_FLOAT;
            out.u.f = a + sign * b;
        }
        Write(e.key, out);
        return HTN_OK;
    }

    // Returns 1 planned, 0 failed, <0 error.
    int PlanTask(int32_t taskId, int32_t depth) {
        const Task& task = domain->tasks[taskId];
        if (task.kind == kPrimitive) {
            const Primitive& p = domain->primitives[task.index];
            const int ok = AllSatisfied(work.slots, p.conditions);
            if (ok != 1) {
                return ok;
            }
            for (const Effect& e : p.effects) {
                const int r = ApplyEffect(e);
                if (r != HTN_OK) {
                    return r;
                }
            }
            plan.push_back(taskId);
            return 1;
        }
        if (depth >= maxDepth) {
            return 0;
        }
        const Compound& c = domain->compounds[task.index];
        const size_t frame = feasible.size();
        for (int32_t m : c.methods) {
            const Method& method = domain->methods[m];
            int ok = AllSatisfied(work.slots, method.conditions);
            if (ok < 0) {
                return ok;
            }
            for (size_t k = 0; ok == 1 && k < method.callbacks.size(); ++k) {
                ok = method.callbacks[k].check(&work, method.callbacks[k].user) != 0 ? 1 : 0;
            }
            if (ok == 1) {
                feasible.push_back(m);
            }
        }
        // Depth-first strategy: feasible methods in port order.
        const size_t frameEnd = feasible.size();
        for (size_t k = frame; k < frameEnd; ++k) {
            const Method& method = domain->methods[feasible[k]];
            const size_t checkpoint = log.size();
            const size_t planStart = plan.size();
            int r = 1;
            for (int32_t sub : method.subtasks) {
                r = PlanTask(sub, depth + 1);
                if (r != 1) {
                    break;
                }
            }
            if (r < 0) {
                return r;
            }
            if (r == 1) {
                feasible.resize(frame); // commit: keep the log so an outer trial can still roll back
                return 1;
            }
            Rollback(checkpoint);
            plan.resize(planStart);
        }
        feasible.resize(frame);
        return 0;
    }
};

extern "C" {

htn_domain* htn_domain_create(void) { return new (std::nothrow) htn_domain(); }

void htn_domain_destroy(htn_domain* domain) { delete domain; }

int32_t htn_intern_key(htn_domain* domain, const char* key) {
    if (!domain || !key) {
        return HTN_ERR_ARG;
    }
    return Intern(domain->keyIds, key, static_cast<int32_t>(domain->keyIds.size()));
}

static int32_t AddTask(htn_domain* domain, const char* id, int32_t kind) {
    if (!domain || !id || domain->taskIds.count(id)) {
        return HTN_ERR_ARG;
    }
    const int32_t taskId = static_cast<int32_t>(domain->tasks.size());
    const int32_t index = static_cast<int32_t>(kind == kPrimitive ? domain->primitives.size() : domain->compounds.size());
    if (kind == kPrimitive) {
        domain->primitives.emplace_back();
    } else {
        domain->compounds.emplace_back();
    }
    domain->tasks.push_back(Task{kind, id, index});
    domain->taskIds.emplace(id, taskId);
    return taskId;
}

int32_t htn_add_primitive(htn_domain* domain, const char* id) { return AddTask(domain, id, kPrimitive); }

int32_t htn_add_compound(htn_domain* domain, const char* id) { return AddTask(domain, id, kCompound); }

static bool IsTask(const htn_domain* d, int32_t task, int32_t kind) {
    return d && task >= 0 && static_cast<size_t>(task) < d->tasks.size() && d->tasks[task].kind == kind;
}

static bool IsMethod(const htn_domain* d, int32_t method) {
    return d && method >= 0 && static_cast<size_t>(method) < d->methods.size();
}

static bool IsKey(const htn_domain* d, int32_t key) {
    return key >= 0 && static_cast<size_t>(key) < d->keyIds.size();
}

int32_t htn_add_method(htn_domain* domain, int32_t compound, const char* id) {
    if (!IsTask(domain, compound, kCompound) || !id) {
        return HTN_ERR_ARG;
    }
    const int32_t methodId = static_cast<int32_t>(domain->methods.size());
    domain->methods.push_back(Method{id, {}, {}, {}});
    domain->compounds[domain->tasks[compound].index].methods.push_back(methodId);
    return methodId;
}

int32_t htn_primitive_add_condition(htn_domain* domain, int32_t primitive, int32_t key, int32_t op, htn_value value) {
    if (!IsTask(domain, primitive, kPrimitive) || !IsKey(domain, key) || op < HTN_EQ || op > HTN_LE) {
        return HTN_ERR_ARG;
    }
    domain->primitives[domain->tasks[primitive].index].conditions.push_back(Condition{key, op, value});
    return HTN_OK;
}

int32_t htn_primitive_add_effect(htn_domain* domain, int32_t primitive, int32_t key, int32_t op, htn_value value) {
    if (!IsTask(domain, primitive, kPrimitive) || !IsKey(domain, key) || op < HTN_SET || op > HTN_SUB) {
        return HTN_ERR_ARG;
    }
    domain->primitives[domain->tasks[primitive].index].effects.push_back(Effect{key, op, value});
    return HTN_OK;
}

int32_t htn_method_add_condition(htn_domain* domain, int32_t method, int32_t key, int32_t op, htn_value value) {
    if (!IsMethod(domain, method) || !IsKey(domain, key) || op < HTN_EQ || op > HTN_LE) {
        return HTN_ERR_ARG;
    }
    domain->methods[method].conditions.push_back(Condition{key, op, value});
    return HTN_OK;
}

int32_t htn_method_add_callback_condition(htn_domain* domain, int32_t method, htn_check_fn check, void* user) {
    if (!IsMethod(domain, method) || !check) {
        return HTN_ERR_ARG;
    }
    domain->methods[method].callbacks.push_back(Callback{check, user});
    return HTN_OK;
}

int32_t htn_method_add_subtask(htn_domain* domain, int32_t method, int32_t task) {
    if (!IsMethod(domain, method) || !domain || task < 0 || static_cast<size_t>(task) >= domain->tasks.size()) {
        return HTN_ERR_ARG;
    }
    domain->methods[method].subtasks.push_back(task);
    return HTN_OK;
}

htn_state* htn_state_create(const htn_domain* domain) {
    htn_state* state = new (std::nothrow) htn_state();
    if (state && domain) {
        state->slots.resize(domain->keyIds.size());
    }
    return state;
}

void htn_state_destroy(htn_state* state) { delete state; }

int32_t htn_state_set(htn_state* state, int32_t key, htn_value value) {
    if (!state || key < 0 || value.kind < HTN_BOOL || value.kind > HTN_FLOAT) {
        return HTN_ERR_ARG;
    }
    if (static_cast<size_t>(key) >= state->slots.size()) {
        state->slots.resize(key + 1);
    }
    state->slots[key].present = true;
    state->slots[key].value = value;
    return HTN_OK;
}

static const htn_value* Get(const htn_state* state, int32_t key, int32_t kind) {
    if (!state || key < 0 || static_cast<size_t>(key) >= state->slots.size()) {
        return nullptr;
    }
    const Slot& s = state->slots[key];
    return s.present && s.value.kind == kind ? &s.value : nullptr;
}

int32_t htn_state_get_bool(const htn_state* state, int32_t key, int32_t* out) {
    const htn_value* v = Get(state, key, HTN_BOOL);
    if (v && out) {
        *out = static_cast<int32_t>(v->u.i);
    }
    return v ? 1 : 0;
}

int32_t htn_state_get_int(const htn_state* state, int32_t key, int64_t* out) {
    const htn_value* v = Get(state, key, HTN_INT);
    if (v && out) {
        *out = v->u.i;
    }
    return v ? 1 : 0;
}

int32_t htn_state_get_float(const htn_state* state, int32_t key, double* out) {
    const htn_value* v = Get(state, key, HTN_FLOAT);
    if (v && out) {
        *out = v->u.f;
    }
    return v ? 1 : 0;
}

htn_planner* htn_planner_create(const htn_domain* domain, int32_t max_depth) {
    if (!domain || max_depth <= 0) {
        return nullptr;
    }
    htn_planner* planner = new (std::nothrow) htn_planner();
    if (planner) {
        planner->domain = domain;
        planner->maxDepth = max_depth;
    }
    return planner;
}

void htn_planner_destroy(htn_planner* planner) { delete planner; }

int32_t htn_plan(htn_planner* planner, const htn_state* state, const int32_t* roots, int32_t root_count,
                 int32_t* out_task_ids, int32_t capacity, int32_t* out_count) {
    if (!planner || !state || (root_count > 0 && !roots) || !out_count || capacity < 0) {
        return HTN_ERR_ARG;
    }
    const htn_domain* d = planner->domain;
    for (int32_t i = 0; i < root_count; ++i) {
        if (roots[i] < 0 || static_cast<size_t>(roots[i]) >= d->tasks.size()) {
            return HTN_ERR_ARG;
        }
    }
    try {
        planner->work.slots.assign(state->slots.begin(), state->slots.end()); // the one copy
        planner->log.clear();
        planner->plan.clear();
        planner->feasible.clear();
        int r = 1;
        for (int32_t i = 0; i < root_count && r == 1; ++i) {
            r = planner->PlanTask(roots[i], 0);
        }
        *out_count = static_cast<int32_t>(planner->plan.size());
        if (r < 0) {
            return r;
        }
        if (r == 0) {
            return HTN_NO_PLAN;
        }
        if (planner->plan.size() > static_cast<size_t>(capacity) || (capacity > 0 && !out_task_ids)) {
            return HTN_ERR_CAPACITY;
        }
        for (size_t i = 0; i < planner->plan.size(); ++i) {
            out_task_ids[i] = planner->plan[i];
        }
        return HTN_OK;
    } catch (const std::bad_alloc&) {
        return HTN_ERR_VALUE;
    }
}

int32_t htn_noop(int32_t x) { return x + 1; }

int32_t htn_call_check(htn_check_fn check, const htn_state* state, void* user, int32_t times) {
    int32_t sum = 0;
    for (int32_t i = 0; i < times; ++i) {
        sum += check(state, user);
    }
    return sum;
}

} // extern "C"
