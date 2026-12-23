// C ABI over the core. Handles are the core objects themselves behind opaque C types, so a
// free-logic callback receives the planner's simulated state (or the evaluated state) as an
// htn_state*.
#include "htn/htn.h"

#include <algorithm>
#include <cstring>
#include <limits>
#include <memory>
#include <new>
#include <optional>
#include <span>
#include <string>
#include <string_view>
#include <vector>

#include "htn/builder.hpp"
#include "htn/domain.hpp"
#include "htn/execution.hpp"
#include "htn/planner.hpp"
#include "htn/planning_cost.hpp"
#include "htn/stable_id.hpp"
#include "htn/strategies.hpp"
#include "htn/validation.hpp"
#include "htn/world_state.hpp"

// The managed adapters mirror these layouts byte for byte.
static_assert(sizeof(htn_value) == 16, "htn_value layout");
static_assert(sizeof(htn_record) == 32, "htn_record layout");
static_assert(sizeof(htn_error) == 64, "htn_error layout");
static_assert(sizeof(htn_condition) == 24, "htn_condition layout");
static_assert(sizeof(htn_effect) == 48, "htn_effect layout");
static_assert(sizeof(htn_unsatisfied) == 32, "htn_unsatisfied layout");
static_assert(sizeof(htn_group_info) == 24, "htn_group_info layout");
static_assert(sizeof(htn_task_ref) == 8, "htn_task_ref layout");
static_assert(sizeof(htn_compound_summary) == 8, "htn_compound_summary layout");
static_assert(sizeof(htn_method_summary) == 16, "htn_method_summary layout");
static_assert(sizeof(htn_primitive_summary) == 16, "htn_primitive_summary layout");
static_assert(sizeof(htn_issue) == 8, "htn_issue layout");
static_assert(sizeof(htn_infeasible) == 16, "htn_infeasible layout");
static_assert(sizeof(htn_planning_cost) == 40, "htn_planning_cost layout");
static_assert(sizeof(htn_plan_cursor) == 24, "htn_plan_cursor layout");
static_assert(sizeof(htn_violation) == 32, "htn_violation layout");
// The payload views end with pointers: their sizes depend on the platform's pointer size.
static_assert(sizeof(htn_planning_stats) == 24 + 2 * sizeof(void*), "htn_planning_stats layout");
static_assert(sizeof(htn_plan_decision) == 8 + 2 * sizeof(void*), "htn_plan_decision layout");
static_assert(sizeof(htn_trace_entry) == 48 + 5 * sizeof(void*), "htn_trace_entry layout");

namespace {

htn::DomainRecorder* to_core(htn_builder* b) { return reinterpret_cast<htn::DomainRecorder*>(b); }
const htn::DomainRecorder* to_core(const htn_builder* b) { return reinterpret_cast<const htn::DomainRecorder*>(b); }
htn::Domain* to_core(htn_domain* d) { return reinterpret_cast<htn::Domain*>(d); }
const htn::Domain* to_core(const htn_domain* d) { return reinterpret_cast<const htn::Domain*>(d); }
const htn::ValidationReport* to_core(const htn_report* r) { return reinterpret_cast<const htn::ValidationReport*>(r); }
htn::WorldState* to_core(htn_state* s) { return reinterpret_cast<htn::WorldState*>(s); }
const htn::WorldState* to_core(const htn_state* s) { return reinterpret_cast<const htn::WorldState*>(s); }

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

// The C form of a report entry; the key is read from the constraint's condition.
htn_unsatisfied to_unsatisfied(const htn::ConstraintLibrary& library, const htn::Unsatisfied& entry) {
    htn_unsatisfied written{};
    written.constraint = entry.constraint;
    written.condition = entry.condition;
    written.key = entry.is_opaque()
                      ? -1
                      : library.at(entry.constraint).conditions()[static_cast<std::size_t>(entry.condition)].key;
    written.has_actual = entry.has_actual ? 1 : 0;
    written.actual = entry.has_actual ? from_value(entry.actual) : htn_value{};
    return written;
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

// A list of `count` items at `items` (none when count is 0).
template <typename Item>
bool is_list(const Item* items, int32_t count) {
    return count >= 0 && (count == 0 || items != nullptr);
}

bool is_id_list(const int32_t* ids, int32_t count) { return is_list(ids, count); }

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

std::optional<std::string_view> optional_id(const char* id) {
    return id == nullptr ? std::nullopt : std::optional<std::string_view>(id);
}

// Fills `builder` from `count` C conditions; a malformed value is rejected by the recorder.
htn::Status read_conditions(htn::DomainRecorder& recorder, const htn_condition* conditions, int32_t count,
                            htn::ConditionListBuilder& builder) {
    for (int32_t i = 0; i < count && builder.status() == htn::Status::Ok; ++i) {
        htn::Value expected;
        if (!to_value(&conditions[i].expected, expected)) {
            return recorder.reject(htn::Status::Argument, htn::ArgumentKind::Value);
        }
        builder.append(conditions[i].key, conditions[i].op, expected);
    }
    return htn::Status::Ok;
}

// Fills `builder` from `count` C effects; a malformed operand or default is rejected by the recorder.
htn::Status read_effects(htn::DomainRecorder& recorder, const htn_effect* effects, int32_t count,
                         htn::EffectListBuilder& builder) {
    for (int32_t i = 0; i < count && builder.status() == htn::Status::Ok; ++i) {
        const htn_effect& effect = effects[i];
        htn::Value operand;
        if (!to_value(&effect.operand, operand)) {
            return recorder.reject(htn::Status::Argument, htn::ArgumentKind::Value);
        }
        std::optional<htn::Value> default_value;
        if (effect.has_default != 0) {
            htn::Value value;
            if (effect.has_default != 1 || !to_value(&effect.default_value, value)) {
                return recorder.reject(htn::Status::Argument, htn::ArgumentKind::Default);
            }
            default_value = value;
        }
        builder.append(effect.key, effect.op, operand, default_value);
    }
    return htn::Status::Ok;
}

// Runs a recorder call that writes one int32 result, copied out on success.
template <typename Call>
int32_t with_out(htn_builder* builder, int32_t* out, Call call) {
    if (builder == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        int32_t value = -1;
        const htn::Status status = call(*to_core(builder), value);
        if (status == htn::Status::Ok) {
            *out = value;
        }
        return code(status);
    });
}

// Runs a recorder call with no result.
template <typename Call>
int32_t on_builder(htn_builder* builder, Call call) {
    if (builder == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t { return code(call(*to_core(builder))); });
}

// Copies the text of an element `index` below `count` of a domain.
template <typename Text>
int32_t element_text(const htn_domain* domain, int32_t index, std::size_t count, Text text, char* buffer,
                     int32_t capacity, int32_t* out_length) {
    if (domain == nullptr || index < 0 || static_cast<std::size_t>(index) >= count) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(text(*to_core(domain), index), buffer, capacity, out_length);
}

// Writes item `index` of `items` to *out.
template <typename Items>
int32_t list_item(const Items& items, int32_t index, int32_t* out) {
    if (out == nullptr || index < 0 || static_cast<std::size_t>(index) >= items.size()) {
        return HTN_ERR_ARGUMENT;
    }
    *out = items[static_cast<std::size_t>(index)];
    return HTN_OK;
}

// Looks an ID up with `find`: 1 and the index, or 0.
template <typename Find>
int32_t find_index(const htn_domain* domain, const char* id, int32_t* out, Find find) {
    if (domain == nullptr || id == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        const int32_t index = find(*to_core(domain), id);
        if (index < 0) {
            return 0;
        }
        *out = index;
        return 1;
    });
}

bool is_index(int32_t index, std::size_t count) { return index >= 0 && static_cast<std::size_t>(index) < count; }

// Free logic of a method score implemented by a C function pointer.
class CallbackScoreLogic final : public htn::ScoreLogic {
public:
    CallbackScoreLogic(htn_score_fn function, void* user) : function_(function), user_(user) {}

    int32_t score(const htn::WorldState& state, void* context, double& out) const override {
        return function_(reinterpret_cast<const htn_state*>(&state), user_, context, &out);
    }

private:
    htn_score_fn function_;
    void* user_;
};

// A strategy implemented by a C function pointer; the core checks its orders.
class CStrategy final : public htn::CallbackStrategy {
public:
    CStrategy(std::string_view name, htn_strategy_fn function, void* user)
        : htn::CallbackStrategy(name), function_(function), user_(user) {}

private:
    int32_t order_external(const htn::Domain& domain, int32_t compound, std::span<const int32_t> feasible,
                           int32_t depth, const htn::WorldState& state, void* context,
                           std::span<int32_t> out) override {
        return function_(reinterpret_cast<const htn_domain*>(&domain), reinterpret_cast<const htn_state*>(&state),
                         compound, feasible.data(), static_cast<int32_t>(feasible.size()), depth, out.data(), user_,
                         context);
    }

    htn_strategy_fn function_;
    void* user_;
};

// The object behind an htn_strategy: the core strategy, typed views of the built-in kinds with
// diagnostics, and the handle's last error.
struct StrategyHandle {
    std::unique_ptr<htn::MethodSelectionStrategy> strategy;
    htn::RandomStrategy* random = nullptr;
    htn::DeclaredHeuristicStrategy* heuristic = nullptr;
    htn::ErrorInfo error;
};

StrategyHandle* to_core(htn_strategy* s) { return reinterpret_cast<StrategyHandle*>(s); }
const StrategyHandle* to_core(const htn_strategy* s) { return reinterpret_cast<const StrategyHandle*>(s); }

// Wraps a new core strategy in a handle; NULL when out of memory.
template <typename Make>
htn_strategy* new_strategy(Make make) {
#if defined(__cpp_exceptions)
    try {
        auto handle = std::make_unique<StrategyHandle>();
        make(*handle);
        return reinterpret_cast<htn_strategy*>(handle.release());
    } catch (...) {
        return nullptr;
    }
#else
    auto handle = std::make_unique<StrategyHandle>();
    make(*handle);
    return reinterpret_cast<htn_strategy*>(handle.release());
#endif
}

// Declares a score on a declared heuristic; failures land in the handle's last error.
template <typename MakeScore>
int32_t add_score(htn_strategy* strategy, const char* method_id, MakeScore make_score) {
    if (strategy == nullptr || method_id == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    StrategyHandle& handle = *to_core(strategy);
    if (handle.heuristic == nullptr) {
        handle.error = htn::ErrorInfo{};
        handle.error.code = htn::Status::Argument;
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::MethodScore score;
        htn::Status status = make_score(score, handle.error);
        if (status == htn::Status::Ok) {
            status = handle.heuristic->add(method_id, std::move(score), handle.error);
        }
        return code(status);
    });
}

// Copies a strategy's diagnostics (the full count always; Capacity when the buffer is smaller).
int32_t copy_doubles(std::span<const double> values, double* out, int32_t capacity, int32_t* out_count) {
    if (out_count == nullptr || capacity < 0 || (capacity > 0 && out == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    *out_count = static_cast<int32_t>(values.size());
    if (values.size() > static_cast<std::size_t>(capacity)) {
        return HTN_ERR_CAPACITY;
    }
    std::copy(values.begin(), values.end(), out);
    return HTN_OK;
}

// The object behind an htn_planner: the core planner, the event subscriptions made through the ABI
// (each forwarding the payload, converted to its C view, to a C handler), and the buffers of those views,
// reused so that forwarding allocates nothing after warm-up.
struct PlannerHandle {
    PlannerHandle(const htn::Domain& d, htn::MethodSelectionStrategy* strategy, htn::PlannerOptions options)
        : domain(&d), planner(d, strategy, options) {}

    const htn::Domain* domain;
    htn::Planner planner;
    std::vector<std::pair<int64_t, htn::EventSubscription>> subscriptions;
    int64_t next_subscription = 1;
    std::vector<htn_record> records;
    std::vector<htn_infeasible> infeasible;
    std::vector<htn_unsatisfied> conditions;
};

PlannerHandle* handle_of(htn_planner* p) { return reinterpret_cast<PlannerHandle*>(p); }
const PlannerHandle* handle_of(const htn_planner* p) { return reinterpret_cast<const PlannerHandle*>(p); }
htn::Planner* to_core(htn_planner* p) { return &handle_of(p)->planner; }
const htn::Planner* to_core(const htn_planner* p) { return &handle_of(p)->planner; }

htn_record to_record(const htn::Decomposition& r) {
    return htn_record{r.method, r.compound,         r.start,           r.end,
                      r.depth,  r.candidates_start, r.candidate_count, r.failed_count};
}

template <typename Item>
const Item* data_or_null(std::span<const Item> items) {
    return items.empty() ? nullptr : items.data();
}

// Forwards one event to a C handler; a negative result aborts the plan call.
void forward(PlannerHandle& handle, htn_event_fn fn, void* user, int32_t kind, const void* payload) {
    const int32_t result = fn(kind, payload, user, handle.planner.context());
    if (result < 0) {
        handle.planner.abort_plan(result);
    }
}

htn::EventSubscription subscribe_event(PlannerHandle& handle, int32_t kind, htn_event_fn fn, void* user) {
    PlannerHandle* h = &handle;
    switch (kind) {
        case HTN_EVENT_PLAN_BUILT:
            return handle.planner.plan_built().subscribe([h, fn, user](const htn::PlanningStats& stats) {
                const htn_planning_stats view{stats.duration_ticks,
                                              static_cast<int32_t>(stats.feasible_methods.size()),
                                              static_cast<int32_t>(stats.tried_methods.size()),
                                              stats.backtracks,
                                              stats.max_depth,
                                              data_or_null(stats.feasible_methods),
                                              data_or_null(stats.tried_methods)};
                forward(*h, fn, user, HTN_EVENT_PLAN_BUILT, &view);
            });
        case HTN_EVENT_PLAN_DECIDED:
            return handle.planner.plan_decided().subscribe([h, fn, user](const htn::PlanDecision& decision) {
                h->records.clear();
                for (const htn::Decomposition& record : decision.records) {
                    h->records.push_back(to_record(record));
                }
                const htn_plan_decision view{
                    static_cast<int32_t>(h->records.size()), static_cast<int32_t>(decision.candidates.size()),
                    h->records.empty() ? nullptr : h->records.data(), data_or_null(decision.candidates)};
                forward(*h, fn, user, HTN_EVENT_PLAN_DECIDED, &view);
            });
        default:
            return handle.planner.trace_recorded().subscribe([h, fn, user](const htn::PlanningTraceEntry& entry) {
                const htn::ConstraintLibrary& library = h->domain->constraints();
                h->conditions.clear();
                for (const htn::Unsatisfied& condition : entry.conditions) {
                    h->conditions.push_back(to_unsatisfied(library, condition));
                }
                h->infeasible.clear();
                for (const htn::InfeasibleMethod& method : entry.infeasible) {
                    h->infeasible.push_back(
                        htn_infeasible{method.method, method.conditions_start, method.condition_count, 0});
                }
                htn_trace_entry view{};
                view.kind = static_cast<int32_t>(entry.kind);
                view.depth = entry.depth;
                view.task = htn_task_ref{static_cast<int32_t>(entry.task.kind), entry.task.index};
                view.method = entry.method;
                view.start = entry.start;
                view.end = entry.end;
                view.feasible_count = static_cast<int32_t>(entry.feasible.size());
                view.offered_count = static_cast<int32_t>(entry.offered.size());
                view.infeasible_count = static_cast<int32_t>(h->infeasible.size());
                view.condition_count = static_cast<int32_t>(h->conditions.size());
                view.feasible = data_or_null(entry.feasible);
                view.offered = data_or_null(entry.offered);
                view.infeasible = h->infeasible.empty() ? nullptr : h->infeasible.data();
                view.conditions = h->conditions.empty() ? nullptr : h->conditions.data();
                view.state = reinterpret_cast<const htn_state*>(entry.state);
                forward(*h, fn, user, HTN_EVENT_TRACE_RECORDED, &view);
            });
    }
}

// The object behind an htn_cost_recorder: the core recorder and its attachments, reset before it goes.
struct CostRecorderHandle {
    htn::PlanningCostRecorder recorder;
    std::vector<std::pair<int64_t, htn::EventSubscriptionSet>> attachments;
    int64_t next_attachment = 1;
};

CostRecorderHandle* to_core(htn_cost_recorder* r) { return reinterpret_cast<CostRecorderHandle*>(r); }
const CostRecorderHandle* to_core(const htn_cost_recorder* r) { return reinterpret_cast<const CostRecorderHandle*>(r); }

// The object behind an htn_executable_plan: its domain, the plan value and the last failure.
struct PlanHandle {
    explicit PlanHandle(const htn::Domain& d) : domain(&d) {}

    const htn::Domain* domain;
    htn::ExecutablePlan plan;
    htn::ErrorInfo error;
};

PlanHandle* to_core(htn_executable_plan* p) { return reinterpret_cast<PlanHandle*>(p); }
const PlanHandle* to_core(const htn_executable_plan* p) { return reinterpret_cast<const PlanHandle*>(p); }

// The object behind an htn_validation: the core result with its reused buffers, the records converted from the ABI
// and the last failure.
struct ValidationHandle {
    explicit ValidationHandle(const htn::Domain& d) : domain(&d), result(d.symbols()) {}

    const htn::Domain* domain;
    htn::PlanValidation result;
    std::vector<htn::RemainingDecomposition> records;
    htn::ErrorInfo error;
};

ValidationHandle* to_core(htn_validation* v) { return reinterpret_cast<ValidationHandle*>(v); }
const ValidationHandle* to_core(const htn_validation* v) { return reinterpret_cast<const ValidationHandle*>(v); }

// Creates a handle with `make`, NULL when out of memory.
template <typename Handle, typename Make>
Handle* new_handle(Make make) {
#if defined(__cpp_exceptions)
    try {
        return make();
    } catch (...) {
        return nullptr;
    }
#else
    return make();
#endif
}

// Copies `items` into a caller buffer of `capacity` entries (the ABI's list rule), converted by `convert`.
template <typename Out, typename Item, typename Convert>
int32_t copy_list(std::span<const Item> items, Out* out, int32_t capacity, int32_t* out_count, Convert convert) {
    if (out_count == nullptr || capacity < 0 || (capacity > 0 && out == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    *out_count = static_cast<int32_t>(items.size());
    if (items.size() > static_cast<std::size_t>(capacity)) {
        return HTN_ERR_CAPACITY;
    }
    for (std::size_t i = 0; i < items.size(); ++i) {
        out[i] = convert(items[i]);
    }
    return HTN_OK;
}

int32_t identity(int32_t value) { return value; }

}  // namespace

extern "C" {

int32_t htn_abi_version(void) { return HTN_ABI_VERSION; }

int32_t htn_stable_id_from_name(const char* name, char* buffer, int32_t capacity, int32_t* out_length) {
    if (name == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        std::string id;
        htn::ErrorInfo error;
        if (htn::StableId::from_name(name, id, error) != htn::Status::Ok) {
            const int32_t copied = copy_text(error.message, buffer, capacity, out_length);
            return copied == HTN_OK ? HTN_ERR_ARGUMENT : copied;
        }
        return copy_text(id, buffer, capacity, out_length);
    });
}

int32_t htn_stable_id_qualify(const char* prefix, const char* id, char* buffer, int32_t capacity, int32_t* out_length,
                              int32_t* out_argument) {
    if (prefix == nullptr || id == nullptr || out_argument == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        std::string qualified;
        htn::ErrorInfo error;
        *out_argument = HTN_ARG_NONE;
        if (htn::StableId::qualify(prefix, id, qualified, error) != htn::Status::Ok) {
            *out_argument = static_cast<int32_t>(error.argument);
            const int32_t copied = copy_text(error.message, buffer, capacity, out_length);
            return copied == HTN_OK ? HTN_ERR_ARGUMENT : copied;
        }
        return copy_text(qualified, buffer, capacity, out_length);
    });
}

htn_builder* htn_builder_create(const char* name, const char* id) {
    if (name == nullptr) {
        return nullptr;
    }
#if defined(__cpp_exceptions)
    try {
#endif
        auto recorder = std::make_unique<htn::DomainRecorder>(name, optional_id(id));
        return recorder->status() == htn::Status::Ok ? reinterpret_cast<htn_builder*>(recorder.release()) : nullptr;
#if defined(__cpp_exceptions)
    } catch (...) {
        return nullptr;
    }
#endif
}

void htn_builder_destroy(htn_builder* builder) { delete to_core(builder); }

int32_t htn_builder_intern_key(htn_builder* builder, const char* name, int32_t* out_key) {
    if (name == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_key, [&](htn::DomainRecorder& r, int32_t& out) { return r.intern_key(name, out); });
}

int32_t htn_builder_intern_string(htn_builder* builder, const char* text, int32_t* out_id) {
    if (text == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_id, [&](htn::DomainRecorder& r, int32_t& out) { return r.intern_string(text, out); });
}

int32_t htn_builder_add_constraint(htn_builder* builder, const char* name, const htn_condition* conditions,
                                   int32_t count, int32_t* out_constraint) {
    if (name == nullptr || !is_list(conditions, count)) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_constraint, [&](htn::DomainRecorder& r, int32_t& out) {
        htn::ConditionListBuilder list(r.symbols());
        const htn::Status read = read_conditions(r, conditions, count, list);
        return read != htn::Status::Ok ? read : r.add_constraint(name, list, out);
    });
}

int32_t htn_builder_add_constraint_callback(htn_builder* builder, const char* name, int32_t origin_kind,
                                            const char* origin, int32_t source_line, htn_check_fn check, void* user,
                                            int32_t* out_constraint) {
    htn::FreeLogicKind kind = htn::FreeLogicKind::Lambda;
    if (name == nullptr || origin == nullptr || check == nullptr || !to_logic_kind(origin_kind, kind)) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_constraint, [&](htn::DomainRecorder& r, int32_t& out) {
        return r.add_opaque_constraint(name, std::make_shared<CallbackConstraintLogic>(check, user), kind, origin,
                                       source_line, out);
    });
}

int32_t htn_builder_add_effect_set(htn_builder* builder, const char* name, int32_t type, const htn_effect* effects,
                                   int32_t count, int32_t* out_effect_set) {
    if (name == nullptr || !is_list(effects, count)) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_effect_set, [&](htn::DomainRecorder& r, int32_t& out) {
        htn::EffectListBuilder list(r.symbols());
        const htn::Status read = read_effects(r, effects, count, list);
        return read != htn::Status::Ok ? read : r.add_effect_set(name, type, list, out);
    });
}

int32_t htn_builder_add_effect_set_callback(htn_builder* builder, const char* name, int32_t type, int32_t origin_kind,
                                            const char* origin, int32_t source_line, htn_apply_fn apply, void* user,
                                            int32_t* out_effect_set) {
    htn::FreeLogicKind kind = htn::FreeLogicKind::Lambda;
    if (name == nullptr || origin == nullptr || apply == nullptr || !to_logic_kind(origin_kind, kind)) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_effect_set, [&](htn::DomainRecorder& r, int32_t& out) {
        return r.add_opaque_effect_set(name, type, std::make_shared<CallbackEffectLogic>(apply, user), kind, origin,
                                       source_line, out);
    });
}

int32_t htn_builder_new_constraint(htn_builder* builder, const char* name, const htn_condition* conditions,
                                   int32_t count, int32_t* out_object) {
    if (name == nullptr || !is_list(conditions, count)) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_object, [&](htn::DomainRecorder& r, int32_t& out) {
        htn::ConditionListBuilder list(r.symbols());
        const htn::Status read = read_conditions(r, conditions, count, list);
        return read != htn::Status::Ok ? read : r.new_constraint(name, list, out);
    });
}

int32_t htn_builder_new_constraint_callback(htn_builder* builder, const char* name, int32_t origin_kind,
                                            const char* origin, int32_t source_line, htn_check_fn check, void* user,
                                            int32_t* out_object) {
    htn::FreeLogicKind kind = htn::FreeLogicKind::Lambda;
    if (name == nullptr || origin == nullptr || check == nullptr || !to_logic_kind(origin_kind, kind)) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_object, [&](htn::DomainRecorder& r, int32_t& out) {
        return r.new_opaque_constraint(name, std::make_shared<CallbackConstraintLogic>(check, user), kind, origin,
                                       source_line, out);
    });
}

int32_t htn_builder_new_effect_set(htn_builder* builder, const char* name, int32_t type, const htn_effect* effects,
                                   int32_t count, int32_t* out_object) {
    if (name == nullptr || !is_list(effects, count)) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_object, [&](htn::DomainRecorder& r, int32_t& out) {
        htn::EffectListBuilder list(r.symbols());
        const htn::Status read = read_effects(r, effects, count, list);
        return read != htn::Status::Ok ? read : r.new_effect_set(name, type, list, out);
    });
}

int32_t htn_builder_new_effect_set_callback(htn_builder* builder, const char* name, int32_t type, int32_t origin_kind,
                                            const char* origin, int32_t source_line, htn_apply_fn apply, void* user,
                                            int32_t* out_object) {
    htn::FreeLogicKind kind = htn::FreeLogicKind::Lambda;
    if (name == nullptr || origin == nullptr || apply == nullptr || !to_logic_kind(origin_kind, kind)) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_object, [&](htn::DomainRecorder& r, int32_t& out) {
        return r.new_opaque_effect_set(name, type, std::make_shared<CallbackEffectLogic>(apply, user), kind, origin,
                                       source_line, out);
    });
}

int32_t htn_builder_register_constraint(htn_builder* builder, int32_t object, int32_t* out_constraint) {
    return with_out(builder, out_constraint,
                    [&](htn::DomainRecorder& r, int32_t& out) { return r.register_constraint(object, out); });
}

int32_t htn_builder_register_effect_set(htn_builder* builder, int32_t object, int32_t* out_effect_set) {
    return with_out(builder, out_effect_set,
                    [&](htn::DomainRecorder& r, int32_t& out) { return r.register_effect_set(object, out); });
}

int32_t htn_builder_include(htn_builder* builder, const htn_domain* other) {
    if (other == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return on_builder(builder, [&](htn::DomainRecorder& r) { return r.include(*to_core(other)); });
}

int32_t htn_builder_compound(htn_builder* builder, const char* name, const char* id, int32_t* out_compound) {
    if (name == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_compound, [&](htn::DomainRecorder& r, int32_t& out) {
        return r.declare_compound(name, optional_id(id), out);
    });
}

int32_t htn_builder_behavior(htn_builder* builder, int32_t compound) {
    return on_builder(builder, [&](htn::DomainRecorder& r) { return r.set_behavior(compound); });
}

int32_t htn_builder_method(htn_builder* builder, int32_t compound, const char* name, const char* id,
                           int32_t* out_method) {
    if (name == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_method, [&](htn::DomainRecorder& r, int32_t& out) {
        return r.declare_method(compound, name, optional_id(id), out);
    });
}

int32_t htn_builder_condition(htn_builder* builder, int32_t method, int32_t object) {
    return on_builder(builder, [&](htn::DomainRecorder& r) { return r.method_condition(method, object); });
}

int32_t htn_builder_condition_named(htn_builder* builder, int32_t method, const char* constraint_name) {
    if (constraint_name == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return on_builder(builder,
                      [&](htn::DomainRecorder& r) { return r.method_condition_named(method, constraint_name); });
}

int32_t htn_builder_invariant(htn_builder* builder, int32_t method, int32_t object) {
    return on_builder(builder, [&](htn::DomainRecorder& r) { return r.method_invariant(method, object); });
}

int32_t htn_builder_invariant_named(htn_builder* builder, int32_t method, const char* constraint_name) {
    if (constraint_name == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return on_builder(builder,
                      [&](htn::DomainRecorder& r) { return r.method_invariant_named(method, constraint_name); });
}

int32_t htn_builder_action(htn_builder* builder, int32_t method, const char* name, const char* id,
                           int32_t* out_primitive) {
    if (name == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return with_out(builder, out_primitive, [&](htn::DomainRecorder& r, int32_t& out) {
        return r.declare_action(method, name, optional_id(id), out);
    });
}

int32_t htn_builder_use_primitive(htn_builder* builder, int32_t method, const char* name_or_id) {
    if (name_or_id == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return on_builder(builder, [&](htn::DomainRecorder& r) { return r.use_primitive(method, name_or_id); });
}

int32_t htn_builder_call(htn_builder* builder, int32_t method, const char* compound_name_or_id) {
    if (compound_name_or_id == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return on_builder(builder, [&](htn::DomainRecorder& r) { return r.call(method, compound_name_or_id); });
}

int32_t htn_builder_do(htn_builder* builder, int32_t primitive, const char* action_id) {
    if (action_id == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return on_builder(builder, [&](htn::DomainRecorder& r) { return r.bind_action(primitive, action_id); });
}

int32_t htn_builder_primitive_condition(htn_builder* builder, int32_t primitive, int32_t object) {
    return on_builder(builder, [&](htn::DomainRecorder& r) { return r.primitive_condition(primitive, object); });
}

int32_t htn_builder_primitive_condition_named(htn_builder* builder, int32_t primitive, const char* constraint_name) {
    if (constraint_name == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return on_builder(builder,
                      [&](htn::DomainRecorder& r) { return r.primitive_condition_named(primitive, constraint_name); });
}

int32_t htn_builder_effect(htn_builder* builder, int32_t primitive, int32_t object) {
    return on_builder(builder, [&](htn::DomainRecorder& r) { return r.primitive_effect(primitive, object); });
}

int32_t htn_builder_effect_named(htn_builder* builder, int32_t primitive, const char* effect_set_name) {
    if (effect_set_name == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return on_builder(builder,
                      [&](htn::DomainRecorder& r) { return r.primitive_effect_named(primitive, effect_set_name); });
}

int32_t htn_builder_build(htn_builder* builder, htn_domain** out_domain) {
    if (builder == nullptr || out_domain == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        std::unique_ptr<htn::Domain> domain;
        const htn::Status status = to_core(builder)->build(domain);
        if (status == htn::Status::Ok) {
            *out_domain = reinterpret_cast<htn_domain*>(domain.release());
        }
        return code(status);
    });
}

int32_t htn_builder_problem_count(const htn_builder* builder) {
    return builder == nullptr ? HTN_ERR_ARGUMENT : static_cast<int32_t>(to_core(builder)->problems().size());
}

int32_t htn_builder_problem_utf8(const htn_builder* builder, int32_t index, char* buffer, int32_t capacity,
                                 int32_t* out_length) {
    if (builder == nullptr || !is_index(index, to_core(builder)->problems().size())) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(builder)->problems()[static_cast<std::size_t>(index)], buffer, capacity, out_length);
}

int32_t htn_builder_last_error(const htn_builder* builder, htn_error* out) {
    if (builder == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    to_error(to_core(builder)->last_error(), out);
    return HTN_OK;
}

int32_t htn_builder_last_error_message(const htn_builder* builder, char* buffer, int32_t capacity,
                                       int32_t* out_length) {
    if (builder == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(builder)->last_error().message, buffer, capacity, out_length);
}

void htn_domain_destroy(htn_domain* domain) { delete to_core(domain); }

int32_t htn_domain_id_utf8(const htn_domain* domain, char* buffer, int32_t capacity, int32_t* out_length) {
    return domain == nullptr ? HTN_ERR_ARGUMENT : copy_text(to_core(domain)->id(), buffer, capacity, out_length);
}

int32_t htn_domain_name_utf8(const htn_domain* domain, char* buffer, int32_t capacity, int32_t* out_length) {
    return domain == nullptr ? HTN_ERR_ARGUMENT : copy_text(to_core(domain)->name(), buffer, capacity, out_length);
}

int32_t htn_domain_key_count(const htn_domain* domain) {
    return domain == nullptr ? HTN_ERR_ARGUMENT : to_core(domain)->symbols().keys.size();
}

int32_t htn_domain_key_utf8(const htn_domain* domain, int32_t key, char* buffer, int32_t capacity,
                            int32_t* out_length) {
    if (domain == nullptr || !to_core(domain)->symbols().keys.contains(key)) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(domain)->symbols().keys.text(key), buffer, capacity, out_length);
}

int32_t htn_domain_find_key(const htn_domain* domain, const char* name, int32_t* out_key) {
    return find_index(domain, name, out_key,
                      [](const htn::Domain& d, const char* text) { return d.symbols().keys.find(text); });
}

int32_t htn_domain_string_count(const htn_domain* domain) {
    return domain == nullptr ? HTN_ERR_ARGUMENT : to_core(domain)->symbols().strings.size();
}

int32_t htn_domain_string_utf8(const htn_domain* domain, int32_t id, char* buffer, int32_t capacity,
                               int32_t* out_length) {
    if (domain == nullptr || !to_core(domain)->symbols().strings.contains(id)) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(domain)->symbols().strings.text(id), buffer, capacity, out_length);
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

int32_t htn_domain_compound_count(const htn_domain* domain) {
    return domain == nullptr ? HTN_ERR_ARGUMENT : static_cast<int32_t>(to_core(domain)->compounds().size());
}

int32_t htn_domain_primitive_count(const htn_domain* domain) {
    return domain == nullptr ? HTN_ERR_ARGUMENT : static_cast<int32_t>(to_core(domain)->primitives().size());
}

int32_t htn_domain_method_count(const htn_domain* domain) {
    return domain == nullptr ? HTN_ERR_ARGUMENT : static_cast<int32_t>(to_core(domain)->methods().size());
}

int32_t htn_domain_find_compound(const htn_domain* domain, const char* id, int32_t* out_compound) {
    return find_index(domain, id, out_compound,
                      [](const htn::Domain& d, const char* text) { return d.find_compound(text); });
}

int32_t htn_domain_find_primitive(const htn_domain* domain, const char* id, int32_t* out_primitive) {
    return find_index(domain, id, out_primitive,
                      [](const htn::Domain& d, const char* text) { return d.find_primitive(text); });
}

int32_t htn_domain_find_method(const htn_domain* domain, const char* id, int32_t* out_method) {
    return find_index(domain, id, out_method,
                      [](const htn::Domain& d, const char* text) { return d.find_method(text); });
}

int32_t htn_compound_info(const htn_domain* domain, int32_t compound, htn_compound_summary* out) {
    if (domain == nullptr || out == nullptr || !is_index(compound, to_core(domain)->compounds().size())) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::CompoundTask& task = to_core(domain)->compound(compound);
    *out = htn_compound_summary{static_cast<int32_t>(task.methods.size()), task.is_behavior ? 1 : 0};
    return HTN_OK;
}

int32_t htn_compound_id_utf8(const htn_domain* domain, int32_t compound, char* buffer, int32_t capacity,
                             int32_t* out_length) {
    return element_text(
        domain, compound, domain == nullptr ? 0 : to_core(domain)->compounds().size(),
        [](const htn::Domain& d, int32_t i) -> const std::string& { return d.compound(i).id; }, buffer, capacity,
        out_length);
}

int32_t htn_compound_name_utf8(const htn_domain* domain, int32_t compound, char* buffer, int32_t capacity,
                               int32_t* out_length) {
    return element_text(
        domain, compound, domain == nullptr ? 0 : to_core(domain)->compounds().size(),
        [](const htn::Domain& d, int32_t i) -> const std::string& { return d.compound(i).name; }, buffer, capacity,
        out_length);
}

int32_t htn_compound_method(const htn_domain* domain, int32_t compound, int32_t index, int32_t* out_method) {
    if (domain == nullptr || !is_index(compound, to_core(domain)->compounds().size())) {
        return HTN_ERR_ARGUMENT;
    }
    return list_item(to_core(domain)->compound(compound).methods, index, out_method);
}

int32_t htn_method_info(const htn_domain* domain, int32_t method, htn_method_summary* out) {
    if (domain == nullptr || out == nullptr || !to_core(domain)->is_method(method)) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::Method& m = to_core(domain)->method(method);
    *out = htn_method_summary{m.compound, static_cast<int32_t>(m.preconditions.size()),
                              static_cast<int32_t>(m.invariants.size()), static_cast<int32_t>(m.subtasks.size())};
    return HTN_OK;
}

int32_t htn_method_id_utf8(const htn_domain* domain, int32_t method, char* buffer, int32_t capacity,
                           int32_t* out_length) {
    return element_text(
        domain, method, domain == nullptr ? 0 : to_core(domain)->methods().size(),
        [](const htn::Domain& d, int32_t i) -> const std::string& { return d.method(i).id; }, buffer, capacity,
        out_length);
}

int32_t htn_method_name_utf8(const htn_domain* domain, int32_t method, char* buffer, int32_t capacity,
                             int32_t* out_length) {
    return element_text(
        domain, method, domain == nullptr ? 0 : to_core(domain)->methods().size(),
        [](const htn::Domain& d, int32_t i) -> const std::string& { return d.method(i).name; }, buffer, capacity,
        out_length);
}

int32_t htn_method_precondition(const htn_domain* domain, int32_t method, int32_t index, int32_t* out_constraint) {
    if (domain == nullptr || !to_core(domain)->is_method(method)) {
        return HTN_ERR_ARGUMENT;
    }
    return list_item(to_core(domain)->method(method).preconditions, index, out_constraint);
}

int32_t htn_method_invariant(const htn_domain* domain, int32_t method, int32_t index, int32_t* out_constraint) {
    if (domain == nullptr || !to_core(domain)->is_method(method)) {
        return HTN_ERR_ARGUMENT;
    }
    return list_item(to_core(domain)->method(method).invariants, index, out_constraint);
}

int32_t htn_method_subtask(const htn_domain* domain, int32_t method, int32_t index, htn_task_ref* out) {
    if (domain == nullptr || out == nullptr || !to_core(domain)->is_method(method)) {
        return HTN_ERR_ARGUMENT;
    }
    const auto& subtasks = to_core(domain)->method(method).subtasks;
    if (!is_index(index, subtasks.size())) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::TaskRef& task = subtasks[static_cast<std::size_t>(index)];
    *out = htn_task_ref{static_cast<int32_t>(task.kind), task.index};
    return HTN_OK;
}

int32_t htn_primitive_info(const htn_domain* domain, int32_t primitive, htn_primitive_summary* out) {
    if (domain == nullptr || out == nullptr || !is_index(primitive, to_core(domain)->primitives().size())) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::PrimitiveTask& task = to_core(domain)->primitive(primitive);
    *out = htn_primitive_summary{task.has_action ? 1 : 0, static_cast<int32_t>(task.preconditions.size()),
                                 static_cast<int32_t>(task.effect_sets.size()), 0};
    return HTN_OK;
}

int32_t htn_primitive_id_utf8(const htn_domain* domain, int32_t primitive, char* buffer, int32_t capacity,
                              int32_t* out_length) {
    return element_text(
        domain, primitive, domain == nullptr ? 0 : to_core(domain)->primitives().size(),
        [](const htn::Domain& d, int32_t i) -> const std::string& { return d.primitive(i).id; }, buffer, capacity,
        out_length);
}

int32_t htn_primitive_name_utf8(const htn_domain* domain, int32_t primitive, char* buffer, int32_t capacity,
                                int32_t* out_length) {
    return element_text(
        domain, primitive, domain == nullptr ? 0 : to_core(domain)->primitives().size(),
        [](const htn::Domain& d, int32_t i) -> const std::string& { return d.primitive(i).name; }, buffer, capacity,
        out_length);
}

int32_t htn_primitive_action_id_utf8(const htn_domain* domain, int32_t primitive, char* buffer, int32_t capacity,
                                     int32_t* out_length) {
    return element_text(
        domain, primitive, domain == nullptr ? 0 : to_core(domain)->primitives().size(),
        [](const htn::Domain& d, int32_t i) -> const std::string& { return d.primitive(i).action_id; }, buffer,
        capacity, out_length);
}

int32_t htn_primitive_precondition(const htn_domain* domain, int32_t primitive, int32_t index,
                                   int32_t* out_constraint) {
    if (domain == nullptr || !is_index(primitive, to_core(domain)->primitives().size())) {
        return HTN_ERR_ARGUMENT;
    }
    return list_item(to_core(domain)->primitive(primitive).preconditions, index, out_constraint);
}

int32_t htn_primitive_effect_set(const htn_domain* domain, int32_t primitive, int32_t index, int32_t* out_effect_set) {
    if (domain == nullptr || !is_index(primitive, to_core(domain)->primitives().size())) {
        return HTN_ERR_ARGUMENT;
    }
    return list_item(to_core(domain)->primitive(primitive).effect_sets, index, out_effect_set);
}

int32_t htn_domain_validate(const htn_domain* domain, const char* action_ids, int32_t count, htn_report** out_report) {
    if (domain == nullptr || out_report == nullptr || count < 0 || (count > 0 && action_ids == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        htn::ActionIdSet catalog;
        const char* next = action_ids;
        for (int32_t i = 0; i < count; ++i) {
            const std::string_view id(next);
            catalog.add(id);
            next += id.size() + 1;
        }
        const htn::DomainValidator validator(action_ids != nullptr ? &catalog : nullptr);
        auto report = std::make_unique<htn::ValidationReport>(validator.validate(*to_core(domain)));
        *out_report = reinterpret_cast<htn_report*>(report.release());
        return HTN_OK;
    });
}

void htn_report_destroy(htn_report* report) { delete to_core(static_cast<const htn_report*>(report)); }

int32_t htn_report_count(const htn_report* report) {
    return report == nullptr ? HTN_ERR_ARGUMENT : static_cast<int32_t>(to_core(report)->issues().size());
}

int32_t htn_report_issue(const htn_report* report, int32_t index, htn_issue* out) {
    if (report == nullptr || out == nullptr || !is_index(index, to_core(report)->issues().size())) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::ValidationIssue& issue = to_core(report)->issues()[static_cast<std::size_t>(index)];
    *out = htn_issue{static_cast<int32_t>(issue.severity), static_cast<int32_t>(issue.element_kind)};
    return HTN_OK;
}

int32_t htn_report_code_utf8(const htn_report* report, int32_t index, char* buffer, int32_t capacity,
                             int32_t* out_length) {
    if (report == nullptr || !is_index(index, to_core(report)->issues().size())) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(report)->issues()[static_cast<std::size_t>(index)].code, buffer, capacity, out_length);
}

int32_t htn_report_element_id_utf8(const htn_report* report, int32_t index, char* buffer, int32_t capacity,
                                   int32_t* out_length) {
    if (report == nullptr || !is_index(index, to_core(report)->issues().size())) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(report)->issues()[static_cast<std::size_t>(index)].element_id, buffer, capacity,
                     out_length);
}

int32_t htn_report_message_utf8(const htn_report* report, int32_t index, char* buffer, int32_t capacity,
                                int32_t* out_length) {
    if (report == nullptr || !is_index(index, to_core(report)->issues().size())) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(report)->issues()[static_cast<std::size_t>(index)].message, buffer, capacity, out_length);
}

htn_state* htn_state_create(const htn_domain* domain) {
    if (domain == nullptr) {
        return nullptr;
    }
    const htn::Domain* core = to_core(domain);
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

int32_t htn_state_find_key(const htn_state* state, const char* name, int32_t* out_key) {
    if (state == nullptr || name == nullptr || out_key == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        const int32_t key = to_core(state)->symbols().keys.find(name);
        if (key < 0) {
            return 0;
        }
        *out_key = key;
        return 1;
    });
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
            out[i] = to_unsatisfied(library, entries[i]);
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

htn_planner* htn_planner_create(const htn_domain* domain, htn_strategy* strategy, int32_t max_depth) {
    if (domain == nullptr || max_depth < htn::Planner::kMinDepth || max_depth > htn::Planner::kMaxDepth) {
        return nullptr;
    }
    const htn::Domain* core = to_core(domain);
    htn::MethodSelectionStrategy* order = strategy == nullptr ? nullptr : to_core(strategy)->strategy.get();
    const htn::PlannerOptions options{max_depth};
#if defined(__cpp_exceptions)
    try {
        return reinterpret_cast<htn_planner*>(new PlannerHandle(*core, order, options));
    } catch (...) {
        return nullptr;
    }
#else
    return reinterpret_cast<htn_planner*>(new PlannerHandle(*core, order, options));
#endif
}

void htn_planner_destroy(htn_planner* planner) { delete handle_of(planner); }

int32_t htn_plan(htn_planner* planner, const htn_state* state, const htn_task_ref* roots, int32_t root_count,
                 void* context) {
    if (planner == nullptr || state == nullptr || !is_list(roots, root_count)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        if (to_core(planner)->is_planning()) {
            // Reentrant: the buffer below is in use by the outer call.
            return code(to_core(planner)->plan(*to_core(state), {}, context));
        }
        std::vector<htn::TaskRef>& refs = to_core(planner)->root_buffer();
        refs.clear();
        for (int32_t i = 0; i < root_count; ++i) {
            if (roots[i].kind != HTN_TASK_PRIMITIVE && roots[i].kind != HTN_TASK_COMPOUND) {
                return HTN_ERR_ARGUMENT;
            }
            refs.push_back(htn::TaskRef{static_cast<htn::TaskKind>(roots[i].kind), roots[i].index});
        }
        return code(to_core(planner)->plan(*to_core(state), refs, context));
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
        out[i] = to_record(records[i]);
    }
    return HTN_OK;
}

int32_t htn_planner_candidates(const htn_planner* planner, int32_t* out, int32_t capacity, int32_t* out_count) {
    if (planner == nullptr || out_count == nullptr || capacity < 0 || (capacity > 0 && out == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    const auto& candidates = to_core(planner)->candidates();
    *out_count = static_cast<int32_t>(candidates.size());
    if (candidates.size() > static_cast<std::size_t>(capacity)) {
        return HTN_ERR_CAPACITY;
    }
    std::copy(candidates.begin(), candidates.end(), out);
    return HTN_OK;
}

const htn_state* htn_planner_state(const htn_planner* planner) {
    return planner == nullptr ? nullptr : reinterpret_cast<const htn_state*>(&to_core(planner)->simulated());
}

int32_t htn_planner_subscribe(htn_planner* planner, int32_t event_kind, htn_event_fn fn, void* user,
                              int64_t* out_subscription) {
    if (planner == nullptr || fn == nullptr || out_subscription == nullptr
        || (event_kind != HTN_EVENT_PLAN_BUILT && event_kind != HTN_EVENT_PLAN_DECIDED
            && event_kind != HTN_EVENT_TRACE_RECORDED)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        PlannerHandle& handle = *handle_of(planner);
        const int64_t id = handle.next_subscription++;
        handle.subscriptions.emplace_back(id, subscribe_event(handle, event_kind, fn, user));
        *out_subscription = id;
        return HTN_OK;
    });
}

int32_t htn_planner_unsubscribe(htn_planner* planner, int64_t subscription) {
    if (planner == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    auto& subscriptions = handle_of(planner)->subscriptions;
    for (auto it = subscriptions.begin(); it != subscriptions.end(); ++it) {
        if (it->first == subscription) {
            htn::EventSubscription removed = std::move(it->second);
            subscriptions.erase(it);
            removed.reset();
            break;
        }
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

htn_executable_plan* htn_executable_plan_create(const htn_domain* domain) {
    if (domain == nullptr) {
        return nullptr;
    }
    return new_handle<htn_executable_plan>(
        [domain] { return reinterpret_cast<htn_executable_plan*>(new PlanHandle(*to_core(domain))); });
}

htn_executable_plan* htn_executable_plan_copy(const htn_executable_plan* plan) {
    if (plan == nullptr) {
        return nullptr;
    }
    return new_handle<htn_executable_plan>([plan] {
        auto* copy = new PlanHandle(*to_core(plan)->domain);
        copy->plan = to_core(plan)->plan;
        return reinterpret_cast<htn_executable_plan*>(copy);
    });
}

void htn_executable_plan_destroy(htn_executable_plan* plan) { delete to_core(plan); }

int32_t htn_executable_plan_assign(htn_executable_plan* plan, const int32_t* tasks, int32_t task_count,
                                   const htn_record* records, int32_t record_count, const int32_t* candidates,
                                   int32_t candidate_count) {
    if (plan == nullptr || !is_id_list(tasks, task_count) || !is_list(records, record_count)
        || !is_id_list(candidates, candidate_count)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        PlanHandle& handle = *to_core(plan);
        std::vector<htn::Decomposition> list;
        list.reserve(static_cast<std::size_t>(record_count));
        for (int32_t i = 0; i < record_count; ++i) {
            const htn_record& r = records[i];
            list.push_back(htn::Decomposition{r.method, r.compound, r.start, r.end, r.depth, r.candidate_start,
                                              r.candidate_count, r.failed_count});
        }
        htn::ExecutablePlan made;
        const htn::Status status = htn::ExecutablePlan::make(
            *handle.domain, std::vector<int32_t>(tasks, tasks + task_count), std::move(list),
            std::vector<int32_t>(candidates, candidates + candidate_count), made, handle.error);
        if (status == htn::Status::Ok) {
            handle.plan = std::move(made);
        }
        return code(status);
    });
}

int32_t htn_executable_plan_assign_planner(htn_executable_plan* plan, const htn_planner* planner) {
    if (plan == nullptr || planner == nullptr || &to_core(planner)->domain() != to_core(plan)->domain) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        PlanHandle& handle = *to_core(plan);
        htn::ExecutablePlan made;
        const htn::Status status = htn::ExecutablePlan::from_planner(*to_core(planner), made, handle.error);
        if (status == htn::Status::Ok) {
            handle.plan = std::move(made);
        }
        return code(status);
    });
}

int32_t htn_executable_plan_advance(htn_executable_plan* plan) {
    if (plan == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    PlanHandle& handle = *to_core(plan);
    return guarded([&]() -> int32_t { return code(handle.plan.advance(handle.plan, handle.error)); });
}

int32_t htn_executable_plan_start_current(htn_executable_plan* plan) {
    if (plan == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    PlanHandle& handle = *to_core(plan);
    return guarded([&]() -> int32_t { return code(handle.plan.start_current(handle.plan, handle.error)); });
}

int32_t htn_executable_plan_cursor(const htn_executable_plan* plan, htn_plan_cursor* out) {
    if (plan == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::ExecutablePlan& core = to_core(plan)->plan;
    out->task_count = static_cast<int32_t>(core.tasks().size());
    out->record_count = static_cast<int32_t>(core.records().size());
    out->candidate_count = static_cast<int32_t>(core.candidates().size());
    out->executed_count = core.executed_count();
    out->current = core.current();
    out->current_started = core.current_started() ? 1 : 0;
    return HTN_OK;
}

int32_t htn_executable_plan_tasks(const htn_executable_plan* plan, int32_t* out, int32_t capacity, int32_t* out_count) {
    if (plan == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_list(to_core(plan)->plan.tasks(), out, capacity, out_count, identity);
}

int32_t htn_executable_plan_records(const htn_executable_plan* plan, htn_record* out, int32_t capacity,
                                    int32_t* out_count) {
    if (plan == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_list(to_core(plan)->plan.records(), out, capacity, out_count, to_record);
}

int32_t htn_executable_plan_candidates(const htn_executable_plan* plan, int32_t* out, int32_t capacity,
                                       int32_t* out_count) {
    if (plan == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_list(to_core(plan)->plan.candidates(), out, capacity, out_count, identity);
}

int32_t htn_executable_plan_remaining_records(const htn_executable_plan* plan, htn_record* out, int32_t* out_opened,
                                              int32_t capacity, int32_t* out_count) {
    if (plan == nullptr || out_count == nullptr || capacity < 0
        || (capacity > 0 && (out == nullptr || out_opened == nullptr))) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::ExecutablePlan& core = to_core(plan)->plan;
    const std::span<const htn::Decomposition> all = core.records();
    const int32_t cursor = core.executed_count();
    int32_t count = 0;
    for (const htn::Decomposition& record : all) {
        if (record.end > cursor || (record.start == cursor && record.end == cursor)) {
            if (count < capacity) {
                htn_record rebased = to_record(record);
                rebased.start = std::max(record.start - cursor, 0);
                rebased.end = record.end - cursor;
                out[count] = rebased;
                out_opened[count] = core.is_opened(record) ? 1 : 0;
            }
            ++count;
        }
    }
    *out_count = count;
    return count > capacity ? HTN_ERR_CAPACITY : HTN_OK;
}

int32_t htn_executable_plan_is_opened(const htn_executable_plan* plan, const htn_record* record, int32_t* out_opened) {
    if (plan == nullptr || record == nullptr || out_opened == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    *out_opened = to_core(plan)->plan.is_opened(record->start, record->end) ? 1 : 0;
    return HTN_OK;
}

int32_t htn_executable_plan_last_error(const htn_executable_plan* plan, htn_error* out) {
    if (plan == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    to_error(to_core(plan)->error, out);
    return HTN_OK;
}

int32_t htn_executable_plan_last_error_message(const htn_executable_plan* plan, char* buffer, int32_t capacity,
                                               int32_t* out_length) {
    if (plan == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(plan)->error.message, buffer, capacity, out_length);
}

htn_validation* htn_validation_create(const htn_domain* domain) {
    if (domain == nullptr) {
        return nullptr;
    }
    return new_handle<htn_validation>(
        [domain] { return reinterpret_cast<htn_validation*>(new ValidationHandle(*to_core(domain))); });
}

void htn_validation_destroy(htn_validation* validation) { delete to_core(validation); }

int32_t htn_validate_plan(htn_validation* validation, const htn_executable_plan* plan, const htn_state* state,
                          void* context) {
    if (validation == nullptr || plan == nullptr || state == nullptr
        || to_core(plan)->domain != to_core(validation)->domain) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        ValidationHandle& handle = *to_core(validation);
        handle.error = htn::ErrorInfo{};
        return code(
            htn::PlanValidator().validate(to_core(plan)->plan, *to_core(state), context, handle.result, handle.error));
    });
}

int32_t htn_validate_remaining(htn_validation* validation, const int32_t* tasks, int32_t task_count,
                               const htn_record* records, const int32_t* opened, int32_t record_count,
                               const htn_state* state, void* context) {
    if (validation == nullptr || state == nullptr || !is_id_list(tasks, task_count) || !is_list(records, record_count)
        || !is_id_list(opened, record_count)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        ValidationHandle& handle = *to_core(validation);
        handle.error = htn::ErrorInfo{};
        handle.records.clear();
        for (int32_t i = 0; i < record_count; ++i) {
            const htn_record& r = records[i];
            handle.records.push_back(
                htn::RemainingDecomposition{r.method, r.compound, r.start, r.end, r.depth, opened[i] != 0, -1});
        }
        return code(htn::PlanValidator().validate(
            *handle.domain, std::span<const int32_t>(tasks, static_cast<std::size_t>(task_count)), handle.records,
            *to_core(state), context, handle.result, handle.error));
    });
}

int32_t htn_validation_violation(const htn_validation* validation, htn_violation* out) {
    if (validation == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::PlanValidation& result = to_core(validation)->result;
    if (result.is_valid()) {
        return 0;
    }
    const htn::PlanViolation& violation = result.violation();
    out->kind = static_cast<int32_t>(violation.kind);
    out->plan_index = violation.plan_index;
    out->replan_target = violation.replan_target;
    out->method = violation.method;
    out->task = violation.task;
    out->condition_count = static_cast<int32_t>(result.failed_conditions().size());
    out->key_count = static_cast<int32_t>(result.failed_condition_keys().size());
    out->reserved = 0;
    return 1;
}

int32_t htn_validation_conditions(const htn_validation* validation, htn_unsatisfied* out, int32_t capacity,
                                  int32_t* out_count) {
    if (validation == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::ConstraintLibrary& library = to_core(validation)->domain->constraints();
    return copy_list(to_core(validation)->result.failed_conditions(), out, capacity, out_count,
                     [&library](const htn::Unsatisfied& entry) { return to_unsatisfied(library, entry); });
}

int32_t htn_validation_keys(const htn_validation* validation, int32_t* out, int32_t capacity, int32_t* out_count) {
    if (validation == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_list(to_core(validation)->result.failed_condition_keys(), out, capacity, out_count, identity);
}

const htn_state* htn_validation_state(const htn_validation* validation) {
    return validation == nullptr
               ? nullptr
               : reinterpret_cast<const htn_state*>(&to_core(validation)->result.state_before_violation());
}

int32_t htn_validation_last_error(const htn_validation* validation, htn_error* out) {
    if (validation == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    to_error(to_core(validation)->error, out);
    return HTN_OK;
}

int32_t htn_validation_last_error_message(const htn_validation* validation, char* buffer, int32_t capacity,
                                          int32_t* out_length) {
    if (validation == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(validation)->error.message, buffer, capacity, out_length);
}

htn_strategy* htn_strategy_create_depth_first(void) {
    return new_strategy([](StrategyHandle& handle) { handle.strategy = std::make_unique<htn::DepthFirstStrategy>(); });
}

htn_strategy* htn_strategy_create_random(int32_t seed) {
    return new_strategy([seed](StrategyHandle& handle) {
        auto random = std::make_unique<htn::RandomStrategy>(seed);
        handle.random = random.get();
        handle.strategy = std::move(random);
    });
}

htn_strategy* htn_strategy_create_declared_heuristic(void) {
    return new_strategy([](StrategyHandle& handle) {
        auto heuristic = std::make_unique<htn::DeclaredHeuristicStrategy>();
        handle.heuristic = heuristic.get();
        handle.strategy = std::move(heuristic);
    });
}

int32_t htn_heuristic_add_constant(htn_strategy* strategy, const char* method_id, double value) {
    return add_score(strategy, method_id, [value](htn::MethodScore& score, htn::ErrorInfo&) {
        score = htn::MethodScore::constant(value);
        return htn::Status::Ok;
    });
}

int32_t htn_heuristic_add_key(htn_strategy* strategy, const char* method_id, const char* key) {
    if (key == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return add_score(strategy, method_id, [key](htn::MethodScore& score, htn::ErrorInfo& error) {
        return htn::MethodScore::from_key(key, score, error);
    });
}

int32_t htn_heuristic_add_callback(htn_strategy* strategy, const char* method_id, htn_score_fn score_fn, void* user) {
    return add_score(strategy, method_id, [score_fn, user](htn::MethodScore& score, htn::ErrorInfo&) {
        score = htn::MethodScore::from_logic(
            score_fn == nullptr ? nullptr : std::make_shared<CallbackScoreLogic>(score_fn, user));
        return htn::Status::Ok;
    });
}

int32_t htn_heuristic_scored_count(const htn_strategy* strategy) {
    if (strategy == nullptr || to_core(strategy)->heuristic == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return static_cast<int32_t>(to_core(strategy)->heuristic->scored_method_ids().size());
}

int32_t htn_heuristic_scored_id_utf8(const htn_strategy* strategy, int32_t index, char* buffer, int32_t capacity,
                                     int32_t* out_length) {
    if (strategy == nullptr || to_core(strategy)->heuristic == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    const auto ids = to_core(strategy)->heuristic->scored_method_ids();
    if (!is_index(index, ids.size())) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(ids[static_cast<std::size_t>(index)], buffer, capacity, out_length);
}

int32_t htn_heuristic_find_unknown_method_ids(const htn_strategy* strategy, const htn_domain* domain, char* buffer,
                                              int32_t capacity, int32_t* out_length, int32_t* out_count) {
    if (strategy == nullptr || to_core(strategy)->heuristic == nullptr || domain == nullptr || out_length == nullptr
        || out_count == nullptr || capacity < 0 || (capacity > 0 && buffer == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        std::vector<std::string> ids;
        to_core(strategy)->heuristic->find_unknown_method_ids(*to_core(domain), ids);
        std::string packed;
        for (const std::string& id : ids) {
            packed.append(id).push_back('\0');
        }
        if (packed.size() > static_cast<std::size_t>(std::numeric_limits<int32_t>::max())) {
            return HTN_ERR_CAPACITY;
        }
        *out_length = static_cast<int32_t>(packed.size());
        *out_count = static_cast<int32_t>(ids.size());
        if (packed.size() > static_cast<std::size_t>(capacity)) {
            return HTN_ERR_CAPACITY;
        }
        if (!packed.empty()) {
            std::memcpy(buffer, packed.data(), packed.size());
        }
        return HTN_OK;
    });
}

htn_strategy* htn_strategy_create_callback(const char* name, htn_strategy_fn order, void* user) {
    if (name == nullptr || order == nullptr) {
        return nullptr;
    }
    return new_strategy(
        [&](StrategyHandle& handle) { handle.strategy = std::make_unique<CStrategy>(name, order, user); });
}

void htn_strategy_destroy(htn_strategy* strategy) { delete to_core(strategy); }

int32_t htn_strategy_order(htn_strategy* strategy, const htn_domain* domain, const htn_state* state, int32_t compound,
                           const int32_t* feasible, int32_t count, int32_t depth, void* context, int32_t* out_order) {
    if (strategy == nullptr || !is_domain_state(domain, state) || !is_list(feasible, count)
        || (count > 0 && out_order == nullptr)) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        StrategyHandle& handle = *to_core(strategy);
        const auto size = static_cast<std::size_t>(count);
        return code(handle.strategy->order_methods(*to_core(domain), compound, std::span<const int32_t>(feasible, size),
                                                   depth, *to_core(state), context, std::span<int32_t>(out_order, size),
                                                   handle.error));
    });
}

int32_t htn_strategy_last_draws(const htn_strategy* strategy, double* out, int32_t capacity, int32_t* out_count) {
    if (strategy == nullptr || to_core(strategy)->random == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_doubles(to_core(strategy)->random->last_draws(), out, capacity, out_count);
}

int32_t htn_strategy_last_scores(const htn_strategy* strategy, double* out, int32_t capacity, int32_t* out_count) {
    if (strategy == nullptr || to_core(strategy)->heuristic == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_doubles(to_core(strategy)->heuristic->last_scores(), out, capacity, out_count);
}

int32_t htn_strategy_last_error(const htn_strategy* strategy, htn_error* out) {
    if (strategy == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    to_error(to_core(strategy)->error, out);
    return HTN_OK;
}

int32_t htn_strategy_last_error_message(const htn_strategy* strategy, char* buffer, int32_t capacity,
                                        int32_t* out_length) {
    if (strategy == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return copy_text(to_core(strategy)->error.message, buffer, capacity, out_length);
}

htn_cost_recorder* htn_cost_recorder_create(void) {
#if defined(__cpp_exceptions)
    try {
        return reinterpret_cast<htn_cost_recorder*>(new CostRecorderHandle());
    } catch (...) {
        return nullptr;
    }
#else
    return reinterpret_cast<htn_cost_recorder*>(new CostRecorderHandle());
#endif
}

void htn_cost_recorder_destroy(htn_cost_recorder* recorder) { delete to_core(recorder); }

int32_t htn_cost_recorder_attach(htn_cost_recorder* recorder, htn_planner* planner, int64_t* out_attachment) {
    if (recorder == nullptr || planner == nullptr || out_attachment == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    return guarded([&]() -> int32_t {
        CostRecorderHandle& handle = *to_core(recorder);
        const int64_t id = handle.next_attachment++;
        handle.attachments.emplace_back(id, handle.recorder.attach(*to_core(planner)));
        *out_attachment = id;
        return HTN_OK;
    });
}

int32_t htn_cost_recorder_detach(htn_cost_recorder* recorder, int64_t attachment) {
    if (recorder == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    auto& attachments = to_core(recorder)->attachments;
    for (auto it = attachments.begin(); it != attachments.end(); ++it) {
        if (it->first == attachment) {
            htn::EventSubscriptionSet removed = std::move(it->second);
            attachments.erase(it);
            removed.reset();
            break;
        }
    }
    return HTN_OK;
}

int32_t htn_cost_recorder_reset(htn_cost_recorder* recorder) {
    if (recorder == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    to_core(recorder)->recorder.reset();
    return HTN_OK;
}

int32_t htn_cost_recorder_snapshot(const htn_cost_recorder* recorder, htn_planning_cost* out) {
    if (recorder == nullptr || out == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    const htn::PlanningCost cost = to_core(recorder)->recorder.snapshot();
    *out = htn_planning_cost{cost.total_duration_ticks,
                             cost.plans_built,
                             cost.replans(),
                             cost.feasible_methods,
                             cost.tried_methods,
                             cost.backtracks,
                             cost.max_depth,
                             cost.decisions,
                             0};
    return HTN_OK;
}

int32_t htn_planning_cost_text_utf8(const htn_planning_cost* cost, char* buffer, int32_t capacity,
                                    int32_t* out_length) {
    if (cost == nullptr) {
        return HTN_ERR_ARGUMENT;
    }
    htn::PlanningCost core;
    core.plans_built = cost->plans_built;
    core.total_duration_ticks = cost->total_duration_ticks;
    core.feasible_methods = cost->feasible_methods;
    core.tried_methods = cost->tried_methods;
    core.backtracks = cost->backtracks;
    core.max_depth = cost->max_depth;
    core.decisions = cost->decisions;
    return copy_appended([&](std::string& text) { text = core.to_string(); }, buffer, capacity, out_length);
}

}  // extern "C"
