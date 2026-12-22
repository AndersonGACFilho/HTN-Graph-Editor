// C ABI over the core. Handles are the core objects themselves behind opaque C types, so a
// free-logic callback receives the planner's simulated state as an htn_state*.
#include "htn/htn.h"

#include <memory>
#include <new>
#include <span>

#include "htn/domain.hpp"
#include "htn/planner.hpp"
#include "htn/world_state.hpp"

// The managed adapters mirror these layouts byte for byte.
static_assert(sizeof(htn_value) == 16, "htn_value layout");
static_assert(sizeof(htn_record) == 24, "htn_record layout");
static_assert(sizeof(htn_error) == 48, "htn_error layout");

namespace {

htn::Domain* to_core(htn_domain* d) { return reinterpret_cast<htn::Domain*>(d); }
const htn::Domain* to_core(const htn_domain* d) { return reinterpret_cast<const htn::Domain*>(d); }
htn::WorldState* to_core(htn_state* s) { return reinterpret_cast<htn::WorldState*>(s); }
const htn::WorldState* to_core(const htn_state* s) { return reinterpret_cast<const htn::WorldState*>(s); }
htn::Planner* to_core(htn_planner* p) { return reinterpret_cast<htn::Planner*>(p); }
const htn::Planner* to_core(const htn_planner* p) { return reinterpret_cast<const htn::Planner*>(p); }

int32_t code(htn::Status status) { return static_cast<int32_t>(status); }

// Operators of the full effect model (Set to Not, as in the C# core); the core supports a prefix.
constexpr int32_t kEffectOperatorCount = 9;

// Runs `body`, turning any C++ exception (only std::bad_alloc in practice) into a status code,
// so nothing unwinds through the C boundary. Without exceptions, allocation failure aborts.
template <typename Body>
int32_t guarded(Body body) {
#if defined(__cpp_exceptions)
    try {
        return body();
    } catch (const std::bad_alloc&) {
        return HTN_ERR_OUT_OF_MEMORY;
    } catch (...) {
        return HTN_ERR_ARGUMENT;
    }
#else
    return body();
#endif
}

bool to_value(const htn_value* in, htn::Value& out) {
    if (in == nullptr) {
        return false;
    }
    switch (in->kind) {
        case HTN_KIND_BOOL:
            if (in->u.i != 0 && in->u.i != 1) {
                return false;
            }
            out = htn::Value::from_bool(in->u.i != 0);
            return true;
        case HTN_KIND_INT: out = htn::Value::from_int(in->u.i); return true;
        case HTN_KIND_FLOAT: out = htn::Value::from_float(in->u.f); return true;
        default: return false;
    }
}

htn_value from_value(const htn::Value& value) {
    htn_value out{};
    out.kind = static_cast<int32_t>(value.kind());
    if (value.kind() == htn::ValueKind::Float) {
        out.u.f = value.as_float();
    } else {
        out.u.i = value.kind() == htn::ValueKind::Bool ? (value.as_bool() ? 1 : 0) : value.as_int();
    }
    return out;
}

void to_error(const htn::ErrorInfo& in, htn_error* out) {
    out->code = code(in.code);
    out->element = in.element;
    out->element_kind = static_cast<int32_t>(in.element_kind);
    out->key = in.key;
    out->op = in.op;
    out->op_kind = static_cast<int32_t>(in.op_kind);
    out->left_kind = in.left_kind;
    out->right_kind = in.right_kind;
    out->a = in.a;
    out->b = in.b;
}

// Free logic implemented by a C function pointer.
class CallbackFreeLogic final : public htn::FreeLogic {
public:
    CallbackFreeLogic(htn_check_fn function, void* user) : function_(function), user_(user) {}

    int32_t check(const htn::WorldState& state, void* context) const override {
        return function_(reinterpret_cast<const htn_state*>(&state), user_, context);
    }

private:
    htn_check_fn function_;
    void* user_;
};

template <typename Add>
int32_t add_task(htn_domain* domain, const char* id, int32_t* out_task, Add add) {
    if (domain == nullptr || id == nullptr || out_task == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&] {
        htn::TaskId task = -1;
        const htn::Status status = (to_core(domain)->*add)(id, task);
        if (status == htn::Status::Ok) {
            *out_task = task;
        }
        return code(status);
    });
}

}  // namespace

extern "C" {

int32_t htn_abi_version(void) { return HTN_ABI_VERSION; }

htn_domain* htn_domain_create(void) { return reinterpret_cast<htn_domain*>(new (std::nothrow) htn::Domain()); }

void htn_domain_destroy(htn_domain* domain) { delete to_core(domain); }

int32_t htn_domain_intern_key(htn_domain* domain, const char* name, int32_t* out_key) {
    if (domain == nullptr || name == nullptr || out_key == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&] {
        htn::KeyId key = -1;
        const htn::Status status = to_core(domain)->intern_key(name, key);
        if (status == htn::Status::Ok) {
            *out_key = key;
        }
        return code(status);
    });
}

int32_t htn_domain_add_primitive(htn_domain* domain, const char* id, int32_t* out_task) {
    return add_task(domain, id, out_task, &htn::Domain::add_primitive);
}

int32_t htn_domain_add_compound(htn_domain* domain, const char* id, int32_t* out_task) {
    return add_task(domain, id, out_task, &htn::Domain::add_compound);
}

int32_t htn_domain_add_method(htn_domain* domain, int32_t compound, const char* id, int32_t* out_method) {
    if (domain == nullptr || id == nullptr || out_method == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&] {
        htn::MethodId method = -1;
        const htn::Status status = to_core(domain)->add_method(compound, id, method);
        if (status == htn::Status::Ok) {
            *out_method = method;
        }
        return code(status);
    });
}

int32_t htn_primitive_add_condition(htn_domain* domain, int32_t primitive, int32_t key, int32_t op,
                                    const htn_value* value) {
    htn::Condition condition;
    if (domain == nullptr || !to_value(value, condition.expected) || !htn::is_condition_op(op)) {
        return HTN_ERR_ARGUMENT;
    }
    condition.key = key;
    condition.op = static_cast<htn::ConditionOp>(op);
    return guarded([&] { return code(to_core(domain)->add_primitive_condition(primitive, condition)); });
}

int32_t htn_primitive_add_effect(htn_domain* domain, int32_t primitive, int32_t key, int32_t op,
                                 const htn_value* operand, const htn_value* default_value) {
    htn::Effect effect;
    if (domain == nullptr || !to_value(operand, effect.operand)) {
        return HTN_ERR_ARGUMENT;
    }
    if (default_value != nullptr) {
        if (!to_value(default_value, effect.default_value)) {
            return HTN_ERR_ARGUMENT;
        }
        effect.has_default = true;
    }
    if (!htn::is_effect_op(op)) {
        return op >= 0 && op < kEffectOperatorCount ? HTN_ERR_UNSUPPORTED : HTN_ERR_ARGUMENT;
    }
    effect.key = key;
    effect.op = static_cast<htn::EffectOp>(op);
    return guarded([&] { return code(to_core(domain)->add_primitive_effect(primitive, effect)); });
}

int32_t htn_method_add_condition(htn_domain* domain, int32_t method, int32_t key, int32_t op,
                                 const htn_value* value) {
    htn::Condition condition;
    if (domain == nullptr || !to_value(value, condition.expected) || !htn::is_condition_op(op)) {
        return HTN_ERR_ARGUMENT;
    }
    condition.key = key;
    condition.op = static_cast<htn::ConditionOp>(op);
    return guarded([&] { return code(to_core(domain)->add_method_condition(method, condition)); });
}

int32_t htn_method_add_callback(htn_domain* domain, int32_t method, htn_check_fn check, void* user) {
    if (domain == nullptr || check == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&] {
        return code(to_core(domain)->add_method_free_logic(method, std::make_unique<CallbackFreeLogic>(check, user)));
    });
}

int32_t htn_method_add_subtask(htn_domain* domain, int32_t method, int32_t task) {
    if (domain == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&] { return code(to_core(domain)->add_method_subtask(method, task)); });
}

int32_t htn_domain_last_error(const htn_domain* domain, htn_error* out) {
    if (domain == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    to_error(to_core(domain)->last_error(), out);
    return HTN_OK;
}

htn_state* htn_state_create(htn_domain* domain) {
    if (domain == nullptr) {
        return nullptr;
    }
    htn::Domain* core = to_core(domain);
    core->freeze();
#if defined(__cpp_exceptions)
    try {
        return reinterpret_cast<htn_state*>(new htn::WorldState(core->key_count()));
    } catch (...) {
        return nullptr;
    }
#else
    return reinterpret_cast<htn_state*>(new htn::WorldState(core->key_count()));
#endif
}

void htn_state_destroy(htn_state* state) { delete to_core(state); }

int32_t htn_state_set(htn_state* state, int32_t key, const htn_value* value) {
    htn::Value v;
    if (state == nullptr || !to_value(value, v) || key < 0
        || static_cast<std::size_t>(key) >= to_core(state)->key_count()) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&] {
        to_core(state)->set(key, v);
        return HTN_OK;
    });
}

int32_t htn_state_get(const htn_state* state, int32_t key, htn_value* out) {
    if (state == nullptr || out == nullptr || key < 0 || static_cast<std::size_t>(key) >= to_core(state)->key_count()) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::Value* value = to_core(state)->find(key);
    if (value == nullptr) {
        return 0;
    }
    *out = from_value(*value);
    return 1;
}

htn_planner* htn_planner_create(htn_domain* domain, int32_t max_depth) {
    if (domain == nullptr || max_depth < htn::Planner::kMinDepth || max_depth > htn::Planner::kMaxDepth) {
        return nullptr;
    }
    htn::Domain* core = to_core(domain);
    core->freeze();
#if defined(__cpp_exceptions)
    try {
        return reinterpret_cast<htn_planner*>(new htn::Planner(*core, max_depth));
    } catch (...) {
        return nullptr;
    }
#else
    return reinterpret_cast<htn_planner*>(new htn::Planner(*core, max_depth));
#endif
}

void htn_planner_destroy(htn_planner* planner) { delete to_core(planner); }

int32_t htn_plan(htn_planner* planner, const htn_state* state, const int32_t* roots, int32_t root_count,
                 void* context) {
    if (planner == nullptr || state == nullptr || root_count < 0 || (root_count > 0 && roots == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&] {
        const std::span<const htn::TaskId> span(roots, static_cast<std::size_t>(root_count));
        return code(to_core(planner)->plan(*to_core(state), span, context));
    });
}

int32_t htn_planner_tasks(const htn_planner* planner, int32_t* out, int32_t capacity, int32_t* out_count) {
    if (planner == nullptr || out_count == nullptr || capacity < 0 || (capacity > 0 && out == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    const auto& tasks = to_core(planner)->tasks();
    *out_count = static_cast<int32_t>(tasks.size());
    if (tasks.size() > static_cast<std::size_t>(capacity)) {
        return HTN_ERR_CAPACITY;
    }
    for (std::size_t i = 0; i < tasks.size(); ++i) {
        out[i] = tasks[i];
    }
    return HTN_OK;
}

int32_t htn_planner_records(const htn_planner* planner, htn_record* out, int32_t capacity, int32_t* out_count) {
    if (planner == nullptr || out_count == nullptr || capacity < 0 || (capacity > 0 && out == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    const auto& records = to_core(planner)->records();
    *out_count = static_cast<int32_t>(records.size());
    if (records.size() > static_cast<std::size_t>(capacity)) {
        return HTN_ERR_CAPACITY;
    }
    for (std::size_t i = 0; i < records.size(); ++i) {
        const htn::Decomposition& r = records[i];
        out[i] = htn_record{r.method, r.compound, r.start, r.end, r.depth, 0};
    }
    return HTN_OK;
}

int32_t htn_planner_planned_roots(const htn_planner* planner) {
    return planner == nullptr ? HTN_ERR_ARGUMENT : to_core(planner)->planned_roots();
}

int32_t htn_planner_last_error(const htn_planner* planner, htn_error* out) {
    if (planner == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    to_error(to_core(planner)->last_error(), out);
    return HTN_OK;
}

}  // extern "C"
