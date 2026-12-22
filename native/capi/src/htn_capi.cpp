// C ABI over the core. Handles are the core objects themselves behind opaque C types, so a
// free-logic callback receives the planner's simulated state (or the evaluated state) as an
// htn_state*.
#include "htn/htn.h"

#include <cstring>
#include <limits>
#include <memory>
#include <new>
#include <optional>
#include <span>
#include <string>
#include <string_view>
#include <vector>

#include "htn/domain.hpp"
#include "htn/planner.hpp"
#include "htn/world_state.hpp"

// The managed adapters mirror these layouts byte for byte.
static_assert(sizeof(htn_value) == 16, "htn_value layout");
static_assert(sizeof(htn_record) == 24, "htn_record layout");
static_assert(sizeof(htn_error) == 64, "htn_error layout");
static_assert(sizeof(htn_condition) == 24, "htn_condition layout");
static_assert(sizeof(htn_effect) == 48, "htn_effect layout");
static_assert(sizeof(htn_unsatisfied) == 32, "htn_unsatisfied layout");
static_assert(sizeof(htn_group_info) == 24, "htn_group_info layout");

namespace {

htn::Domain* to_core(htn_domain* d) { return reinterpret_cast<htn::Domain*>(d); }
const htn::Domain* to_core(const htn_domain* d) { return reinterpret_cast<const htn::Domain*>(d); }
htn::WorldState* to_core(htn_state* s) { return reinterpret_cast<htn::WorldState*>(s); }
const htn::WorldState* to_core(const htn_state* s) { return reinterpret_cast<const htn::WorldState*>(s); }
htn::Planner* to_core(htn_planner* p) { return reinterpret_cast<htn::Planner*>(p); }
const htn::Planner* to_core(const htn_planner* p) { return reinterpret_cast<const htn::Planner*>(p); }

int32_t code(htn::Status status) { return static_cast<int32_t>(status); }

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
        case HTN_KIND_STRING:
            if (in->u.i < 0 || in->u.i > std::numeric_limits<int32_t>::max()) {
                return false;
            }
            out = htn::Value::from_string(static_cast<htn::StringId>(in->u.i));
            return true;
        default: return false;
    }
}

// A value whose String id (if any) names a string of `state`.
bool to_state_value(const htn::WorldState& state, const htn_value* in, htn::Value& out) {
    return to_value(in, out) && (out.kind() != htn::ValueKind::String || state.is_string(out.as_string()));
}

htn_value from_value(const htn::Value& value) {
    htn_value out{};
    out.kind = static_cast<int32_t>(value.kind());
    switch (value.kind()) {
        case htn::ValueKind::Float: out.u.f = value.as_float(); break;
        case htn::ValueKind::Bool: out.u.i = value.as_bool() ? 1 : 0; break;
        case htn::ValueKind::String: out.u.i = value.as_string(); break;
        default: out.u.i = value.as_int(); break;
    }
    return out;
}

// Copies `text` and a terminator into a caller buffer (the ABI's text rule).
int32_t copy_text(std::string_view text, char* buffer, int32_t capacity, int32_t* out_length) {
    if (out_length == nullptr || capacity < 0 || (capacity > 0 && buffer == nullptr)
        || text.size() >= static_cast<std::size_t>(std::numeric_limits<int32_t>::max())) {
        return HTN_ERR_ARGUMENT;
    }
    *out_length = static_cast<int32_t>(text.size());
    if (text.size() >= static_cast<std::size_t>(capacity)) {
        return HTN_ERR_CAPACITY;
    }
    if (!text.empty()) {
        std::memcpy(buffer, text.data(), text.size());
    }
    buffer[text.size()] = '\0';
    return HTN_OK;
}

bool is_state_key(const htn_state* state, int32_t key) { return state != nullptr && to_core(state)->is_key(key); }

void to_error(const htn::ErrorInfo& in, htn_error* out) {
    out->code = code(in.code);
    out->element = in.element;
    out->element_kind = static_cast<int32_t>(in.element_kind);
    out->key = in.key;
    out->op = in.op;
    out->op_kind = static_cast<int32_t>(in.op_kind);
    out->left_kind = in.left_kind;
    out->right_kind = in.right_kind;
    out->group = in.group;
    out->group_kind = static_cast<int32_t>(in.group_kind);
    out->argument = static_cast<int32_t>(in.argument);
    out->reserved = 0;
    out->a = in.a;
    out->b = in.b;
}

// Free logic of a constraint implemented by a C function pointer.
class CallbackConstraintLogic final : public htn::ConstraintLogic {
public:
    CallbackConstraintLogic(htn_check_fn function, void* user) : function_(function), user_(user) {}

    int32_t check(const htn::WorldState& state, void* context) const override {
        return function_(reinterpret_cast<const htn_state*>(&state), user_, context);
    }

    bool equals(const htn::ConstraintLogic& other) const override {
        const auto* same = dynamic_cast<const CallbackConstraintLogic*>(&other);
        return same != nullptr && same->function_ == function_ && same->user_ == user_;
    }

private:
    htn_check_fn function_;
    void* user_;
};

// Free logic of an effect set implemented by a C function pointer.
class CallbackEffectLogic final : public htn::EffectLogic {
public:
    CallbackEffectLogic(htn_apply_fn function, void* user) : function_(function), user_(user) {}

    int32_t apply(htn::WorldState& state, void* context) const override {
        return function_(reinterpret_cast<htn_state*>(&state), user_, context);
    }

    bool equals(const htn::EffectLogic& other) const override {
        const auto* same = dynamic_cast<const CallbackEffectLogic*>(&other);
        return same != nullptr && same->function_ == function_ && same->user_ == user_;
    }

private:
    htn_apply_fn function_;
    void* user_;
};

bool to_logic_kind(int32_t kind, htn::FreeLogicKind& out) {
    if (kind != HTN_LOGIC_LAMBDA && kind != HTN_LOGIC_CLASS) {
        return false;
    }
    out = static_cast<htn::FreeLogicKind>(kind);
    return true;
}

htn_condition from_condition(const htn::Condition& condition) {
    return htn_condition{condition.key, static_cast<int32_t>(condition.op), from_value(condition.expected)};
}

htn_effect from_effect(const htn::Effect& effect) {
    htn_effect out{};
    out.key = effect.key;
    out.op = static_cast<int32_t>(effect.op);
    out.operand = from_value(effect.operand);
    out.has_default = effect.has_default ? 1 : 0;
    out.default_value = effect.has_default ? from_value(effect.default_value) : htn_value{};
    return out;
}

// A state of `domain` (same symbols), so constraint and effect ids of the domain apply to it.
bool is_domain_state(const htn_domain* domain, const htn_state* state) {
    return domain != nullptr && state != nullptr && &to_core(state)->symbols() == &to_core(domain)->symbols();
}

// A list of `count` ids at `ids` (none when count is 0).
bool is_id_list(const int32_t* ids, int32_t count) { return count >= 0 && (count == 0 || ids != nullptr); }

htn_group_info constraint_info(const htn::Constraint& constraint) {
    htn_group_info info{};
    info.count = static_cast<int32_t>(constraint.conditions().size());
    info.opaque = constraint.is_opaque() ? 1 : 0;
    info.origin_kind = constraint.is_opaque() ? static_cast<int32_t>(constraint.origin().kind()) : -1;
    info.source_line = constraint.is_opaque() ? constraint.origin().source_line() : 0;
    return info;
}

htn_group_info effect_set_info(const htn::EffectSet& effect_set) {
    htn_group_info info{};
    info.count = static_cast<int32_t>(effect_set.effects().size());
    info.opaque = effect_set.is_opaque() ? 1 : 0;
    info.type = static_cast<int32_t>(effect_set.type());
    info.origin_kind = effect_set.is_opaque() ? static_cast<int32_t>(effect_set.origin().kind()) : -1;
    info.source_line = effect_set.is_opaque() ? effect_set.origin().source_line() : 0;
    return info;
}

// Copies the text `append` writes (the text-out rule).
template <typename Append>
int32_t copy_appended(Append append, char* buffer, int32_t capacity, int32_t* out_length) {
    return guarded([&]() -> int32_t {
        std::string text;
        append(text);
        return copy_text(text, buffer, capacity, out_length);
    });
}

// Looks a name up in a library: OK with the id, or NOT_FOUND with the core message in `message`.
template <typename Library>
int32_t get_by_name(const Library& library, const char* name, int32_t* out, char* message, int32_t capacity,
                    int32_t* out_length) {
    return guarded([&]() -> int32_t {
        htn::ErrorInfo error;
        int32_t id = -1;
        const htn::Status status = library.get(name, id, error);
        if (status == htn::Status::Ok) {
            *out = id;
            return HTN_OK;
        }
        const int32_t copied = copy_text(error.message, message, capacity, out_length);
        return copied == HTN_ERR_ARGUMENT ? copied : code(status);
    });
}

template <typename Add>
int32_t add_task(htn_domain* domain, const char* id, int32_t* out_task, Add add) {
    if (domain == nullptr || id == nullptr || out_task == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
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
    return guarded([&]() -> int32_t {
        htn::KeyId key = -1;
        const htn::Status status = to_core(domain)->intern_key(name, key);
        if (status == htn::Status::Ok) {
            *out_key = key;
        }
        return code(status);
    });
}

int32_t htn_domain_intern_string(htn_domain* domain, const char* text, int32_t* out_id) {
    if (domain == nullptr || text == nullptr || out_id == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::StringId id = -1;
        const htn::Status status = to_core(domain)->intern_string(text, id);
        if (status == htn::Status::Ok) {
            *out_id = id;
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
    return guarded([&]() -> int32_t {
        htn::MethodId method = -1;
        const htn::Status status = to_core(domain)->add_method(compound, id, method);
        if (status == htn::Status::Ok) {
            *out_method = method;
        }
        return code(status);
    });
}

int32_t htn_domain_add_constraint(htn_domain* domain, const char* name, const htn_condition* conditions, int32_t count,
                                  int32_t* out_constraint) {
    if (domain == nullptr || name == nullptr || out_constraint == nullptr || count < 0
        || (count > 0 && conditions == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::Domain* core = to_core(domain);
        htn::ConditionListBuilder builder(core->symbols());
        for (int32_t i = 0; i < count && builder.status() == htn::Status::Ok; ++i) {
            htn::Value expected;
            if (!to_value(&conditions[i].expected, expected)) {
                return code(core->reject(htn::Status::Argument, htn::ArgumentKind::Value));
            }
            builder.append(conditions[i].key, conditions[i].op, expected);
        }
        htn::ConstraintId id = -1;
        const htn::Status status = core->add_constraint(name, builder, id);
        if (status == htn::Status::Ok) {
            *out_constraint = id;
        }
        return code(status);
    });
}

int32_t htn_domain_add_constraint_callback(htn_domain* domain, const char* name, int32_t origin_kind,
                                           const char* origin, int32_t source_line, htn_check_fn check, void* user,
                                           int32_t* out_constraint) {
    htn::FreeLogicKind kind = htn::FreeLogicKind::Lambda;
    if (domain == nullptr || name == nullptr || origin == nullptr || check == nullptr || out_constraint == nullptr
        || !to_logic_kind(origin_kind, kind)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::ConstraintId id = -1;
        const htn::Status status = to_core(domain)->add_opaque_constraint(
            name, std::make_shared<CallbackConstraintLogic>(check, user), kind, origin, source_line, id);
        if (status == htn::Status::Ok) {
            *out_constraint = id;
        }
        return code(status);
    });
}

int32_t htn_domain_add_effect_set(htn_domain* domain, const char* name, int32_t type, const htn_effect* effects,
                                  int32_t count, int32_t* out_effect_set) {
    if (domain == nullptr || name == nullptr || out_effect_set == nullptr || count < 0
        || (count > 0 && effects == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::Domain* core = to_core(domain);
        htn::EffectListBuilder builder(core->symbols());
        for (int32_t i = 0; i < count && builder.status() == htn::Status::Ok; ++i) {
            const htn_effect& effect = effects[i];
            htn::Value operand;
            if (!to_value(&effect.operand, operand)) {
                return code(core->reject(htn::Status::Argument, htn::ArgumentKind::Value));
            }
            std::optional<htn::Value> default_value;
            if (effect.has_default != 0) {
                htn::Value value;
                if (effect.has_default != 1 || !to_value(&effect.default_value, value)) {
                    return code(core->reject(htn::Status::Argument, htn::ArgumentKind::Default));
                }
                default_value = value;
            }
            builder.append(effect.key, effect.op, operand, default_value);
        }
        htn::EffectSetId id = -1;
        const htn::Status status = core->add_effect_set(name, type, builder, id);
        if (status == htn::Status::Ok) {
            *out_effect_set = id;
        }
        return code(status);
    });
}

int32_t htn_domain_add_effect_set_callback(htn_domain* domain, const char* name, int32_t type, int32_t origin_kind,
                                           const char* origin, int32_t source_line, htn_apply_fn apply, void* user,
                                           int32_t* out_effect_set) {
    htn::FreeLogicKind kind = htn::FreeLogicKind::Lambda;
    if (domain == nullptr || name == nullptr || origin == nullptr || apply == nullptr || out_effect_set == nullptr
        || !to_logic_kind(origin_kind, kind)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::EffectSetId id = -1;
        const htn::Status status = to_core(domain)->add_opaque_effect_set(
            name, type, std::make_shared<CallbackEffectLogic>(apply, user), kind, origin, source_line, id);
        if (status == htn::Status::Ok) {
            *out_effect_set = id;
        }
        return code(status);
    });
}

int32_t htn_primitive_add_constraint(htn_domain* domain, int32_t primitive, int32_t constraint) {
    if (domain == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t { return code(to_core(domain)->add_primitive_constraint(primitive, constraint)); });
}

int32_t htn_primitive_add_effect_set(htn_domain* domain, int32_t primitive, int32_t effect_set) {
    if (domain == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t { return code(to_core(domain)->add_primitive_effect_set(primitive, effect_set)); });
}

int32_t htn_method_add_constraint(htn_domain* domain, int32_t method, int32_t constraint) {
    if (domain == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t { return code(to_core(domain)->add_method_constraint(method, constraint)); });
}

int32_t htn_method_add_subtask(htn_domain* domain, int32_t method, int32_t task) {
    if (domain == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t { return code(to_core(domain)->add_method_subtask(method, task)); });
}

int32_t htn_domain_last_error(const htn_domain* domain, htn_error* out) {
    if (domain == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    to_error(to_core(domain)->last_error(), out);
    return HTN_OK;
}

int32_t htn_domain_last_error_message(const htn_domain* domain, char* buffer, int32_t capacity, int32_t* out_length) {
    if (domain == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(domain)->last_error().message, buffer, capacity, out_length);
}

int32_t htn_domain_constraint_count(const htn_domain* domain) {
    return domain == nullptr ? HTN_ERR_ARGUMENT : to_core(domain)->constraints().size();
}

int32_t htn_domain_find_constraint(const htn_domain* domain, const char* name, int32_t* out_constraint) {
    if (domain == nullptr || name == nullptr || out_constraint == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        const htn::ConstraintId id = to_core(domain)->constraints().find(name);
        if (id < 0) {
            return 0;
        }
        *out_constraint = id;
        return 1;
    });
}

int32_t htn_domain_get_constraint(const htn_domain* domain, const char* name, int32_t* out_constraint, char* message,
                                  int32_t capacity, int32_t* out_length) {
    if (domain == nullptr || name == nullptr || out_constraint == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return get_by_name(to_core(domain)->constraints(), name, out_constraint, message, capacity, out_length);
}

int32_t htn_constraint_info(const htn_domain* domain, int32_t constraint, htn_group_info* out) {
    if (domain == nullptr || out == nullptr || !to_core(domain)->constraints().contains(constraint)) {
        return HTN_ERR_ARGUMENT;
    }
    *out = constraint_info(to_core(domain)->constraints().at(constraint));
    return HTN_OK;
}

int32_t htn_constraint_name_utf8(const htn_domain* domain, int32_t constraint, char* buffer, int32_t capacity,
                                 int32_t* out_length) {
    if (domain == nullptr || !to_core(domain)->constraints().contains(constraint)) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(domain)->constraints().at(constraint).name(), buffer, capacity, out_length);
}

int32_t htn_constraint_origin_utf8(const htn_domain* domain, int32_t constraint, char* buffer, int32_t capacity,
                                   int32_t* out_length) {
    if (domain == nullptr || !to_core(domain)->constraints().contains(constraint)) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::Constraint& found = to_core(domain)->constraints().at(constraint);
    return copy_appended(
        [&](std::string& text) {
            if (found.is_opaque()) {
                found.origin().append_text(text);
            }
        },
        buffer, capacity, out_length);
}

int32_t htn_constraint_condition(const htn_domain* domain, int32_t constraint, int32_t index, htn_condition* out) {
    if (domain == nullptr || out == nullptr || !to_core(domain)->constraints().contains(constraint)) {
        return HTN_ERR_ARGUMENT;
    }
    const auto conditions = to_core(domain)->constraints().at(constraint).conditions();
    if (index < 0 || static_cast<std::size_t>(index) >= conditions.size()) {
        return HTN_ERR_ARGUMENT;
    }
    *out = from_condition(conditions[static_cast<std::size_t>(index)]);
    return HTN_OK;
}

int32_t htn_constraint_condition_text_utf8(const htn_domain* domain, int32_t constraint, int32_t index, char* buffer,
                                           int32_t capacity, int32_t* out_length) {
    if (domain == nullptr || !to_core(domain)->constraints().contains(constraint)) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::Domain* core = to_core(domain);
    const auto conditions = core->constraints().at(constraint).conditions();
    if (index < 0 || static_cast<std::size_t>(index) >= conditions.size()) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_appended(
        [&](std::string& text) {
            htn::append_text(text, conditions[static_cast<std::size_t>(index)], core->symbols());
        },
        buffer, capacity, out_length);
}

int32_t htn_domain_effect_set_count(const htn_domain* domain) {
    return domain == nullptr ? HTN_ERR_ARGUMENT : to_core(domain)->effect_sets().size();
}

int32_t htn_domain_find_effect_set(const htn_domain* domain, const char* name, int32_t* out_effect_set) {
    if (domain == nullptr || name == nullptr || out_effect_set == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        const htn::EffectSetId id = to_core(domain)->effect_sets().find(name);
        if (id < 0) {
            return 0;
        }
        *out_effect_set = id;
        return 1;
    });
}

int32_t htn_domain_get_effect_set(const htn_domain* domain, const char* name, int32_t* out_effect_set, char* message,
                                  int32_t capacity, int32_t* out_length) {
    if (domain == nullptr || name == nullptr || out_effect_set == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return get_by_name(to_core(domain)->effect_sets(), name, out_effect_set, message, capacity, out_length);
}

int32_t htn_effect_set_info(const htn_domain* domain, int32_t effect_set, htn_group_info* out) {
    if (domain == nullptr || out == nullptr || !to_core(domain)->effect_sets().contains(effect_set)) {
        return HTN_ERR_ARGUMENT;
    }
    *out = effect_set_info(to_core(domain)->effect_sets().at(effect_set));
    return HTN_OK;
}

int32_t htn_effect_set_name_utf8(const htn_domain* domain, int32_t effect_set, char* buffer, int32_t capacity,
                                 int32_t* out_length) {
    if (domain == nullptr || !to_core(domain)->effect_sets().contains(effect_set)) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(domain)->effect_sets().at(effect_set).name(), buffer, capacity, out_length);
}

int32_t htn_effect_set_origin_utf8(const htn_domain* domain, int32_t effect_set, char* buffer, int32_t capacity,
                                   int32_t* out_length) {
    if (domain == nullptr || !to_core(domain)->effect_sets().contains(effect_set)) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::EffectSet& found = to_core(domain)->effect_sets().at(effect_set);
    return copy_appended(
        [&](std::string& text) {
            if (found.is_opaque()) {
                found.origin().append_text(text);
            }
        },
        buffer, capacity, out_length);
}

int32_t htn_effect_set_effect(const htn_domain* domain, int32_t effect_set, int32_t index, htn_effect* out) {
    if (domain == nullptr || out == nullptr || !to_core(domain)->effect_sets().contains(effect_set)) {
        return HTN_ERR_ARGUMENT;
    }
    const auto effects = to_core(domain)->effect_sets().at(effect_set).effects();
    if (index < 0 || static_cast<std::size_t>(index) >= effects.size()) {
        return HTN_ERR_ARGUMENT;
    }
    *out = from_effect(effects[static_cast<std::size_t>(index)]);
    return HTN_OK;
}

int32_t htn_effect_set_effect_text_utf8(const htn_domain* domain, int32_t effect_set, int32_t index, char* buffer,
                                        int32_t capacity, int32_t* out_length) {
    if (domain == nullptr || !to_core(domain)->effect_sets().contains(effect_set)) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::Domain* core = to_core(domain);
    const auto effects = core->effect_sets().at(effect_set).effects();
    if (index < 0 || static_cast<std::size_t>(index) >= effects.size()) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_appended(
        [&](std::string& text) { htn::append_text(text, effects[static_cast<std::size_t>(index)], core->symbols()); },
        buffer, capacity, out_length);
}

htn_state* htn_state_create(htn_domain* domain) {
    if (domain == nullptr) {
        return nullptr;
    }
    htn::Domain* core = to_core(domain);
    core->freeze();
#if defined(__cpp_exceptions)
    try {
        return reinterpret_cast<htn_state*>(new htn::WorldState(core->symbols()));
    } catch (...) {
        return nullptr;
    }
#else
    return reinterpret_cast<htn_state*>(new htn::WorldState(core->symbols()));
#endif
}

htn_state* htn_state_copy(const htn_state* state) {
    if (state == nullptr) {
        return nullptr;
    }
    const htn::WorldState* source = to_core(state);
#if defined(__cpp_exceptions)
    try {
        auto copy = std::make_unique<htn::WorldState>(source->symbols());
        copy->assign(*source);
        return reinterpret_cast<htn_state*>(copy.release());
    } catch (...) {
        return nullptr;
    }
#else
    auto* copy = new htn::WorldState(source->symbols());
    copy->assign(*source);
    return reinterpret_cast<htn_state*>(copy);
#endif
}

void htn_state_destroy(htn_state* state) { delete to_core(state); }

int32_t htn_state_set(htn_state* state, int32_t key, const htn_value* value) {
    htn::Value v;
    if (!is_state_key(state, key) || !to_state_value(*to_core(state), value, v)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        to_core(state)->set(key, v);
        return HTN_OK;
    });
}

int32_t htn_state_set_string(htn_state* state, int32_t key, const char* text) {
    if (!is_state_key(state, key) || text == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t { return code(to_core(state)->set_string(key, text)); });
}

int32_t htn_state_get(const htn_state* state, int32_t key, htn_value* out) {
    if (!is_state_key(state, key) || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::Value* value = to_core(state)->find(key);
    if (value == nullptr) {
        return 0;
    }
    *out = from_value(*value);
    return 1;
}

int32_t htn_state_count(const htn_state* state) {
    return state == nullptr ? HTN_ERR_ARGUMENT : to_core(state)->count();
}

int32_t htn_state_version(const htn_state* state, int64_t* out_version) {
    if (state == nullptr || out_version == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    *out_version = to_core(state)->version();
    return HTN_OK;
}

int32_t htn_state_intern_string(htn_state* state, const char* text, int32_t* out_id) {
    if (state == nullptr || text == nullptr || out_id == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::StringId id = -1;
        const htn::Status status = to_core(state)->intern_string(text, id);
        if (status == htn::Status::Ok) {
            *out_id = id;
        }
        return code(status);
    });
}

int32_t htn_state_string_utf8(const htn_state* state, int32_t id, char* buffer, int32_t capacity, int32_t* out_length) {
    if (state == nullptr || !to_core(state)->is_string(id)) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(state)->string_text(id), buffer, capacity, out_length);
}

int32_t htn_state_begin_trial(htn_state* state, int64_t* out_trial) {
    if (state == nullptr || out_trial == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        *out_trial = to_core(state)->begin_trial();
        return HTN_OK;
    });
}

int32_t htn_state_commit_trial(htn_state* state, int64_t trial) {
    return state == nullptr ? HTN_ERR_ARGUMENT : code(to_core(state)->commit_trial(trial));
}

int32_t htn_state_close_trial(htn_state* state, int64_t trial) {
    return state == nullptr ? HTN_ERR_ARGUMENT : code(to_core(state)->close_trial(trial));
}

int32_t htn_state_trial_open(const htn_state* state, int64_t trial) {
    return state == nullptr ? HTN_ERR_ARGUMENT : (to_core(state)->is_trial_open(trial) ? 1 : 0);
}

int32_t htn_state_trial_depth(const htn_state* state) {
    return state == nullptr ? HTN_ERR_ARGUMENT : to_core(state)->trial_depth();
}

int32_t htn_state_compare(htn_state* state, const htn_value* current, int32_t op, const htn_value* expected,
                          int32_t* out_result) {
    htn::Value a;
    htn::Value b;
    if (state == nullptr || out_result == nullptr || !to_state_value(*to_core(state), current, a)
        || !to_state_value(*to_core(state), expected, b) || !htn::is_condition_op(op)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        bool result = false;
        const htn::Status status =
            htn::compare_values(a, static_cast<htn::ConditionOp>(op), b, result, to_core(state)->error());
        if (status == htn::Status::Ok) {
            *out_result = result ? 1 : 0;
        }
        return code(status);
    });
}

int32_t htn_state_apply(htn_state* state, const htn_value* current, int32_t op, const htn_value* operand,
                        htn_value* out) {
    htn::Value a;
    htn::Value b;
    if (state == nullptr || out == nullptr || !to_state_value(*to_core(state), current, a)
        || !to_state_value(*to_core(state), operand, b) || !htn::is_effect_op(op)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::Value result;
        const htn::Status status =
            htn::apply_operator(a, static_cast<htn::EffectOp>(op), b, result, to_core(state)->error());
        if (status == htn::Status::Ok) {
            *out = from_value(result);
        }
        return code(status);
    });
}

int32_t htn_state_value_text_utf8(const htn_state* state, const htn_value* value, char* buffer, int32_t capacity,
                                  int32_t* out_length) {
    htn::Value v;
    if (state == nullptr || !to_state_value(*to_core(state), value, v)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        std::string text;
        to_core(state)->append_value_text(text, v);
        return copy_text(text, buffer, capacity, out_length);
    });
}

int32_t htn_state_text_utf8(const htn_state* state, char* buffer, int32_t capacity, int32_t* out_length) {
    if (state == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t { return copy_text(to_core(state)->to_string(), buffer, capacity, out_length); });
}

int32_t htn_state_last_error(const htn_state* state, htn_error* out) {
    if (state == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    to_error(to_core(state)->last_error(), out);
    return HTN_OK;
}

int32_t htn_state_last_error_message(const htn_state* state, char* buffer, int32_t capacity, int32_t* out_length) {
    if (state == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(state)->last_error().message, buffer, capacity, out_length);
}

int32_t htn_constraints_satisfied(const htn_domain* domain, htn_state* state, const int32_t* constraints, int32_t count,
                                  void* context, int32_t* out_result) {
    if (!is_domain_state(domain, state) || !is_id_list(constraints, count) || out_result == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::WorldState* core = to_core(state);
        bool satisfied = false;
        const htn::Status status =
            htn::are_satisfied(to_core(domain)->constraints(),
                               std::span<const htn::ConstraintId>(constraints, static_cast<std::size_t>(count)), *core,
                               context, satisfied, core->error());
        if (status == htn::Status::Ok) {
            *out_result = satisfied ? 1 : 0;
        }
        return code(status);
    });
}

int32_t htn_constraints_find_unsatisfied(const htn_domain* domain, htn_state* state, const int32_t* constraints,
                                         int32_t count, void* context, htn_unsatisfied* out, int32_t capacity,
                                         int32_t* out_count) {
    if (!is_domain_state(domain, state) || !is_id_list(constraints, count) || out_count == nullptr || capacity < 0
        || (capacity > 0 && out == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::WorldState* core = to_core(state);
        const htn::ConstraintLibrary& library = to_core(domain)->constraints();
        std::vector<htn::Unsatisfied> entries;
        const htn::Status status = htn::find_unsatisfied(
            library, std::span<const htn::ConstraintId>(constraints, static_cast<std::size_t>(count)), *core, context,
            entries, core->error());
        if (status != htn::Status::Ok) {
            return code(status);
        }
        *out_count = static_cast<int32_t>(entries.size());
        if (entries.size() > static_cast<std::size_t>(capacity)) {
            return HTN_ERR_CAPACITY;
        }
        for (std::size_t i = 0; i < entries.size(); ++i) {
            const htn::Unsatisfied& entry = entries[i];
            htn_unsatisfied& written = out[i];
            written.constraint = entry.constraint;
            written.condition = entry.condition;
            written.key =
                entry.is_opaque()
                    ? -1
                    : library.at(entry.constraint).conditions()[static_cast<std::size_t>(entry.condition)].key;
            written.has_actual = entry.has_actual ? 1 : 0;
            written.actual = entry.has_actual ? from_value(entry.actual) : htn_value{};
        }
        return HTN_OK;
    });
}

int32_t htn_constraints_find_unsatisfied_keys(const htn_domain* domain, htn_state* state, const int32_t* constraints,
                                              int32_t count, void* context, int32_t* out_keys, int32_t capacity,
                                              int32_t* out_count) {
    if (!is_domain_state(domain, state) || !is_id_list(constraints, count) || out_count == nullptr || capacity < 0
        || (capacity > 0 && out_keys == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::WorldState* core = to_core(state);
        std::vector<htn::KeyId> keys;
        const htn::Status status =
            htn::find_unsatisfied_keys(to_core(domain)->constraints(),
                                       std::span<const htn::ConstraintId>(constraints, static_cast<std::size_t>(count)),
                                       *core, context, keys, core->error());
        if (status != htn::Status::Ok) {
            return code(status);
        }
        *out_count = static_cast<int32_t>(keys.size());
        if (keys.size() > static_cast<std::size_t>(capacity)) {
            return HTN_ERR_CAPACITY;
        }
        for (std::size_t i = 0; i < keys.size(); ++i) {
            out_keys[i] = keys[i];
        }
        return HTN_OK;
    });
}

int32_t htn_unsatisfied_text_utf8(const htn_domain* domain, const htn_state* state, const htn_unsatisfied* entry,
                                  char* buffer, int32_t capacity, int32_t* out_length) {
    if (!is_domain_state(domain, state) || entry == nullptr
        || !to_core(domain)->constraints().contains(entry->constraint)) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::Constraint& constraint = to_core(domain)->constraints().at(entry->constraint);
    htn::Unsatisfied core_entry;
    core_entry.constraint = entry->constraint;
    core_entry.condition = entry->condition;
    core_entry.has_actual = entry->has_actual != 0;
    const bool valid_condition =
        constraint.is_opaque()
            ? entry->condition == -1
            : entry->condition >= 0 && static_cast<std::size_t>(entry->condition) < constraint.conditions().size();
    if (!valid_condition
        || (core_entry.has_actual && !to_state_value(*to_core(state), &entry->actual, core_entry.actual))) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_appended([&](std::string& text) { htn::append_text(text, core_entry, constraint, *to_core(state)); },
                         buffer, capacity, out_length);
}

int32_t htn_effect_set_apply(const htn_domain* domain, htn_state* state, int32_t effect_set, void* context) {
    if (!is_domain_state(domain, state)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::WorldState* core = to_core(state);
        return code(to_core(domain)->effect_sets().apply(effect_set, *core, context, core->error()));
    });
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
    return guarded([&]() -> int32_t {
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

int32_t htn_planner_last_error_message(const htn_planner* planner, char* buffer, int32_t capacity,
                                       int32_t* out_length) {
    if (planner == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(planner)->last_error().message, buffer, capacity, out_length);
}

}  // extern "C"
