#include "htn/builder.hpp"

#include <algorithm>

#include "htn/stable_id.hpp"
#include "htn/text.hpp"

namespace htn {
namespace {

constexpr const char* kFrozenMessage = "The builder has already built its domain";
constexpr const char* kBlankName = "Name must not be blank";

std::string quoted(std::string_view text) { return std::string("'").append(text).append("'"); }

bool in_pool(int32_t index, std::size_t size) { return index >= 0 && static_cast<std::size_t>(index) < size; }

// C# DomainAssembler.Register: keeps the first item of each name; a different item later is a problem.
template <typename Item>
void register_all(const std::vector<Item>& pool, const std::vector<int32_t>& registrations, const char* plural,
                  std::unordered_map<std::string, int32_t>& by_name, std::vector<int32_t>& order,
                  std::vector<std::string>& problems) {
    for (const int32_t object : registrations) {
        const Item& item = pool[static_cast<std::size_t>(object)];
        const auto found = by_name.find(item.name());
        if (found != by_name.end()) {
            if (found->second != object && !pool[static_cast<std::size_t>(found->second)].equals(item)) {
                problems.push_back(std::string("Two different ").append(plural).append(" named ")
                                   + quoted(item.name()));
            }
            continue;
        }
        by_name.emplace(item.name(), object);
        order.push_back(object);
    }
}

}  // namespace

DomainRecorder::DomainRecorder(std::string_view name, std::optional<std::string_view> id) {
    const std::string_view trimmed = trim_whitespace(name);
    if (trimmed.empty()) {
        initial_.code = Status::Argument;
        initial_.argument = ArgumentKind::Name;
        initial_.message = kBlankName;
        error_ = initial_;
    }
    name_.assign(trimmed);
    if (id.has_value()) {
        explicit_id_ = std::string(trim_whitespace(*id));
    }
}

DomainRecorder::~DomainRecorder() = default;

Status DomainRecorder::fail(Status code, ArgumentKind argument) {
    error_ = ErrorInfo{};
    error_.code = code;
    error_.argument = argument;
    return code;
}

Status DomainRecorder::ensure_not_built() {
    if (initial_.code != Status::Ok) {
        error_ = initial_;
        return error_.code;
    }
    if (built_) {
        fail(Status::Frozen);
        error_.message = kFrozenMessage;
        return Status::Frozen;
    }
    return Status::Ok;
}

Status DomainRecorder::reject(Status code, ArgumentKind argument) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    return fail(code, argument);
}

Status DomainRecorder::require_name(std::string_view text, ArgumentKind argument, std::string& out) {
    const std::string_view trimmed = trim_whitespace(text);
    if (trimmed.empty()) {
        fail(Status::Argument, argument);
        error_.message = kBlankName;
        return Status::Argument;
    }
    out.assign(trimmed);
    return Status::Ok;
}

bool DomainRecorder::is_compound(int32_t compound) const { return in_pool(compound, compounds_.size()); }

bool DomainRecorder::is_method(int32_t method) const { return in_pool(method, methods_.size()); }

bool DomainRecorder::is_primitive(int32_t primitive) const { return in_pool(primitive, primitives_.size()); }

Status DomainRecorder::intern_key(std::string_view name, KeyId& out) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    const Status status = symbols_.keys.intern(name, out);
    return status == Status::Ok ? status : fail(status);
}

Status DomainRecorder::intern_string(std::string_view text, StringId& out) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    const Status status = symbols_.strings.intern(text, out);
    return status == Status::Ok ? status : fail(status);
}

Status DomainRecorder::new_object(Constraint constraint, int32_t& object) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    object = static_cast<int32_t>(constraints_.size());
    constraints_.push_back(std::move(constraint));
    return Status::Ok;
}

Status DomainRecorder::new_object(EffectSet effect_set, int32_t& object) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    object = static_cast<int32_t>(effect_sets_.size());
    effect_sets_.push_back(std::move(effect_set));
    return Status::Ok;
}

Status DomainRecorder::new_constraint(std::string_view name, const ConditionListBuilder& builder, int32_t& object) {
    if (&builder.symbols() != &symbols_) {
        return fail(Status::Argument);
    }
    Constraint constraint;
    if (Constraint::make(name, builder, constraint, error_) != Status::Ok) {
        return error_.code;
    }
    return new_object(std::move(constraint), object);
}

Status DomainRecorder::new_opaque_constraint(std::string_view name, std::shared_ptr<const ConstraintLogic> logic,
                                             FreeLogicKind kind, std::string_view origin, int32_t source_line,
                                             int32_t& object) {
    Constraint constraint;
    if (Constraint::make_opaque(name, std::move(logic), kind, origin, source_line, constraint, error_) != Status::Ok) {
        return error_.code;
    }
    return new_object(std::move(constraint), object);
}

Status DomainRecorder::new_constraint(Constraint constraint, int32_t& object) {
    return new_object(std::move(constraint), object);
}

Status DomainRecorder::new_effect_set(std::string_view name, int32_t type, const EffectListBuilder& builder,
                                      int32_t& object) {
    EffectSet effect_set;
    if (EffectSet::make(name, type, builder, effect_set, error_) != Status::Ok) {
        return error_.code;
    }
    return new_object(std::move(effect_set), object);
}

Status DomainRecorder::new_opaque_effect_set(std::string_view name, int32_t type,
                                             std::shared_ptr<const EffectLogic> logic, FreeLogicKind kind,
                                             std::string_view origin, int32_t source_line, int32_t& object) {
    EffectSet effect_set;
    if (EffectSet::make_opaque(name, type, std::move(logic), kind, origin, source_line, effect_set, error_)
        != Status::Ok) {
        return error_.code;
    }
    return new_object(std::move(effect_set), object);
}

Status DomainRecorder::new_effect_set(EffectSet effect_set, int32_t& object) {
    return new_object(std::move(effect_set), object);
}

void DomainRecorder::register_object(int32_t object, ConstraintId& library_id) {
    constraint_registrations_.push_back(object);
    const Constraint& constraint = constraints_[static_cast<std::size_t>(object)];
    library_id = constraint_library_.find(constraint.name());
    if (library_id < 0) {
        ErrorInfo ignored;
        constraint_library_.add(constraint, library_id, ignored);
    }
}

void DomainRecorder::register_effect_object(int32_t object, EffectSetId& library_id) {
    effect_set_registrations_.push_back(object);
    const EffectSet& effect_set = effect_sets_[static_cast<std::size_t>(object)];
    library_id = effect_set_library_.find(effect_set.name());
    if (library_id < 0) {
        ErrorInfo ignored;
        effect_set_library_.add(effect_set, library_id, ignored);
    }
}

Status DomainRecorder::register_constraint(int32_t object, ConstraintId& library_id) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    if (!in_pool(object, constraints_.size())) {
        return fail(Status::Argument, ArgumentKind::Element);
    }
    register_object(object, library_id);
    return Status::Ok;
}

Status DomainRecorder::register_effect_set(int32_t object, EffectSetId& library_id) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    if (!in_pool(object, effect_sets_.size())) {
        return fail(Status::Argument, ArgumentKind::Element);
    }
    register_effect_object(object, library_id);
    return Status::Ok;
}

Status DomainRecorder::add_constraint(std::string_view name, const ConditionListBuilder& builder,
                                      ConstraintId& library_id) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    if (&builder.symbols() != &symbols_) {
        return fail(Status::Argument);
    }
    Constraint constraint;
    if (Constraint::make(name, builder, constraint, error_) != Status::Ok) {
        return error_.code;
    }
    if (constraint_library_.find(constraint.name()) >= 0) {
        // The library refuses the taken name with its own message and stays unchanged.
        ConstraintId ignored = -1;
        return constraint_library_.add(std::move(constraint), ignored, error_);
    }
    int32_t object = -1;
    new_object(std::move(constraint), object);
    register_object(object, library_id);
    return Status::Ok;
}

Status DomainRecorder::add_opaque_constraint(std::string_view name, std::shared_ptr<const ConstraintLogic> logic,
                                             FreeLogicKind kind, std::string_view origin, int32_t source_line,
                                             ConstraintId& library_id) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    Constraint constraint;
    if (Constraint::make_opaque(name, std::move(logic), kind, origin, source_line, constraint, error_) != Status::Ok) {
        return error_.code;
    }
    if (constraint_library_.find(constraint.name()) >= 0) {
        // The library refuses the taken name with its own message and stays unchanged.
        ConstraintId ignored = -1;
        return constraint_library_.add(std::move(constraint), ignored, error_);
    }
    int32_t object = -1;
    new_object(std::move(constraint), object);
    register_object(object, library_id);
    return Status::Ok;
}

Status DomainRecorder::add_effect_set(std::string_view name, int32_t type, const EffectListBuilder& builder,
                                      EffectSetId& library_id) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    EffectSet effect_set;
    if (EffectSet::make(name, type, builder, effect_set, error_) != Status::Ok) {
        return error_.code;
    }
    if (effect_set_library_.find(effect_set.name()) >= 0) {
        // The library refuses the taken name with its own message and stays unchanged.
        EffectSetId ignored = -1;
        return effect_set_library_.add(std::move(effect_set), ignored, error_);
    }
    int32_t object = -1;
    new_object(std::move(effect_set), object);
    register_effect_object(object, library_id);
    return Status::Ok;
}

Status DomainRecorder::add_opaque_effect_set(std::string_view name, int32_t type,
                                             std::shared_ptr<const EffectLogic> logic, FreeLogicKind kind,
                                             std::string_view origin, int32_t source_line, EffectSetId& library_id) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    EffectSet effect_set;
    if (EffectSet::make_opaque(name, type, std::move(logic), kind, origin, source_line, effect_set, error_)
        != Status::Ok) {
        return error_.code;
    }
    if (effect_set_library_.find(effect_set.name()) >= 0) {
        // The library refuses the taken name with its own message and stays unchanged.
        EffectSetId ignored = -1;
        return effect_set_library_.add(std::move(effect_set), ignored, error_);
    }
    int32_t object = -1;
    new_object(std::move(effect_set), object);
    register_effect_object(object, library_id);
    return Status::Ok;
}

Status DomainRecorder::remap_value(const Domain& other, const Value& value, Value& out) {
    if (value.kind() != ValueKind::String) {
        out = value;
        return Status::Ok;
    }
    StringId id = -1;
    const Status status = symbols_.strings.intern(other.symbols().strings.text(value.as_string()), id);
    if (status != Status::Ok) {
        return fail(status);
    }
    out = Value::from_string(id);
    return Status::Ok;
}

Status DomainRecorder::remap(const Domain& other, const Condition& condition, Condition& out) {
    out = condition;
    const Status status = symbols_.keys.intern(other.symbols().keys.text(condition.key), out.key);
    if (status != Status::Ok) {
        return fail(status);
    }
    return remap_value(other, condition.expected, out.expected);
}

Status DomainRecorder::remap(const Domain& other, const Effect& effect, Effect& out) {
    out = effect;
    const Status status = symbols_.keys.intern(other.symbols().keys.text(effect.key), out.key);
    if (status != Status::Ok) {
        return fail(status);
    }
    if (remap_value(other, effect.operand, out.operand) != Status::Ok) {
        return error_.code;
    }
    return effect.has_default ? remap_value(other, effect.default_value, out.default_value) : Status::Ok;
}

Status DomainRecorder::include(const Domain& other) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    if (std::find(included_sources_.begin(), included_sources_.end(), &other) != included_sources_.end()) {
        return Status::Ok;
    }
    included_sources_.push_back(&other);
    if (!included_ids_.insert(other.id()).second) {
        pending_problems_.push_back("Two included domains share the ID " + quoted(other.id()));
        return Status::Ok;
    }
    const std::string prefix = other.name() + "/";
    const auto qualified = [&](const std::string& id) {
        std::string out;
        ErrorInfo ignored;
        StableId::qualify(other.id(), id, out, ignored);
        return out;
    };
    std::vector<int32_t> constraint_objects;
    for (ConstraintId c = 0; c < other.constraints().size(); ++c) {
        const Constraint& source = other.constraints().at(c);
        std::vector<Condition> conditions(source.conditions().size());
        for (std::size_t i = 0; i < conditions.size(); ++i) {
            if (remap(other, source.conditions()[i], conditions[i]) != Status::Ok) {
                return error_.code;
            }
        }
        constraint_objects.push_back(static_cast<int32_t>(constraints_.size()));
        constraints_.push_back(source.with_name(prefix + source.name(), std::move(conditions)));
    }
    std::vector<int32_t> effect_set_objects;
    for (EffectSetId e = 0; e < other.effect_sets().size(); ++e) {
        const EffectSet& source = other.effect_sets().at(e);
        std::vector<Effect> effects(source.effects().size());
        for (std::size_t i = 0; i < effects.size(); ++i) {
            if (remap(other, source.effects()[i], effects[i]) != Status::Ok) {
                return error_.code;
            }
        }
        effect_set_objects.push_back(static_cast<int32_t>(effect_sets_.size()));
        effect_sets_.push_back(source.with_name(prefix + source.name(), std::move(effects)));
    }
    const auto objects = [](const std::vector<int32_t>& ids, const std::vector<int32_t>& map) {
        std::vector<int32_t> out;
        out.reserve(ids.size());
        for (const int32_t id : ids) {
            out.push_back(map[static_cast<std::size_t>(id)]);
        }
        return out;
    };
    Included included;
    for (const CompoundTask& compound : other.compounds()) {
        included.compounds.push_back(
            CompoundDefinition{qualified(compound.id), prefix + compound.name, compound.is_behavior, {}});
    }
    for (const PrimitiveTask& primitive : other.primitives()) {
        PrimitiveDefinition clone;
        clone.id = qualified(primitive.id);
        clone.name = prefix + primitive.name;
        if (primitive.has_action) {
            clone.action_id = primitive.action_id;
        }
        clone.preconditions = objects(primitive.preconditions, constraint_objects);
        clone.effect_sets = objects(primitive.effect_sets, effect_set_objects);
        included.primitives.push_back(std::move(clone));
    }
    for (std::size_t m = 0; m < other.methods().size(); ++m) {
        const Method& method = other.methods()[m];
        included.methods.push_back(MethodDefinition{qualified(method.id), method.name,
                                                    objects(method.preconditions, constraint_objects),
                                                    objects(method.invariants, constraint_objects), method.subtasks});
        included.compounds[static_cast<std::size_t>(method.compound)].methods.push_back(static_cast<int32_t>(m));
    }
    includes_.push_back(std::move(included));
    for (const int32_t object : constraint_objects) {
        ConstraintId ignored = -1;
        register_object(object, ignored);
    }
    for (const int32_t object : effect_set_objects) {
        EffectSetId ignored = -1;
        register_effect_object(object, ignored);
    }
    return Status::Ok;
}

Status DomainRecorder::declare_compound(std::string_view name, std::optional<std::string_view> id, int32_t& compound) {
    CompoundDeclaration declaration;
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    if (require_name(name, ArgumentKind::Name, declaration.name) != Status::Ok) {
        return error_.code;
    }
    if (id.has_value()) {
        declaration.explicit_id = std::string(trim_whitespace(*id));
    }
    compound = static_cast<int32_t>(compounds_.size());
    compounds_.push_back(std::move(declaration));
    return Status::Ok;
}

Status DomainRecorder::set_behavior(int32_t compound) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    if (!is_compound(compound)) {
        return fail(Status::Argument, ArgumentKind::Element);
    }
    compounds_[static_cast<std::size_t>(compound)].is_behavior = true;
    return Status::Ok;
}

Status DomainRecorder::declare_method(int32_t compound, std::string_view name, std::optional<std::string_view> id,
                                      int32_t& method) {
    MethodDeclaration declaration;
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    if (!is_compound(compound)) {
        return fail(Status::Argument, ArgumentKind::Element);
    }
    if (require_name(name, ArgumentKind::Name, declaration.name) != Status::Ok) {
        return error_.code;
    }
    if (id.has_value()) {
        declaration.explicit_id = std::string(trim_whitespace(*id));
    }
    method = static_cast<int32_t>(methods_.size());
    methods_.push_back(std::move(declaration));
    compounds_[static_cast<std::size_t>(compound)].methods.push_back(method);
    return Status::Ok;
}

Status DomainRecorder::add_reference(std::vector<Reference>& list, int32_t object, std::size_t pool_size) {
    if (!in_pool(object, pool_size)) {
        return fail(Status::Argument, ArgumentKind::Element);
    }
    list.push_back(Reference{object, {}});
    return Status::Ok;
}

Status DomainRecorder::add_reference_named(std::vector<Reference>& list, std::string_view name, ArgumentKind argument) {
    Reference reference;
    if (require_name(name, argument, reference.name) != Status::Ok) {
        return error_.code;
    }
    list.push_back(std::move(reference));
    return Status::Ok;
}

Status DomainRecorder::method_condition(int32_t method, int32_t object) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    return is_method(method)
               ? add_reference(methods_[static_cast<std::size_t>(method)].preconditions, object, constraints_.size())
               : fail(Status::Argument, ArgumentKind::Element);
}

Status DomainRecorder::method_condition_named(int32_t method, std::string_view constraint_name) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    return is_method(method) ? add_reference_named(methods_[static_cast<std::size_t>(method)].preconditions,
                                                   constraint_name, ArgumentKind::ConstraintName)
                             : fail(Status::Argument, ArgumentKind::Element);
}

Status DomainRecorder::method_invariant(int32_t method, int32_t object) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    return is_method(method)
               ? add_reference(methods_[static_cast<std::size_t>(method)].invariants, object, constraints_.size())
               : fail(Status::Argument, ArgumentKind::Element);
}

Status DomainRecorder::method_invariant_named(int32_t method, std::string_view constraint_name) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    return is_method(method) ? add_reference_named(methods_[static_cast<std::size_t>(method)].invariants,
                                                   constraint_name, ArgumentKind::ConstraintName)
                             : fail(Status::Argument, ArgumentKind::Element);
}

Status DomainRecorder::declare_action(int32_t method, std::string_view name, std::optional<std::string_view> id,
                                      int32_t& primitive) {
    PrimitiveDeclaration declaration;
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    if (!is_method(method)) {
        return fail(Status::Argument, ArgumentKind::Element);
    }
    if (require_name(name, ArgumentKind::Name, declaration.name) != Status::Ok) {
        return error_.code;
    }
    if (id.has_value()) {
        declaration.explicit_id = std::string(trim_whitespace(*id));
    }
    primitive = static_cast<int32_t>(primitives_.size());
    primitives_.push_back(std::move(declaration));
    methods_[static_cast<std::size_t>(method)].subtasks.push_back(Subtask{SubtaskKind::Declared, primitive, {}});
    return Status::Ok;
}

Status DomainRecorder::use_primitive(int32_t method, std::string_view name_or_id) {
    Subtask subtask{SubtaskKind::UsePrimitive, -1, {}};
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    if (!is_method(method)) {
        return fail(Status::Argument, ArgumentKind::Element);
    }
    if (require_name(name_or_id, ArgumentKind::NameOrId, subtask.name) != Status::Ok) {
        return error_.code;
    }
    methods_[static_cast<std::size_t>(method)].subtasks.push_back(std::move(subtask));
    return Status::Ok;
}

Status DomainRecorder::call(int32_t method, std::string_view compound_name_or_id) {
    Subtask subtask{SubtaskKind::Call, -1, {}};
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    if (!is_method(method)) {
        return fail(Status::Argument, ArgumentKind::Element);
    }
    if (require_name(compound_name_or_id, ArgumentKind::CompoundNameOrId, subtask.name) != Status::Ok) {
        return error_.code;
    }
    methods_[static_cast<std::size_t>(method)].subtasks.push_back(std::move(subtask));
    return Status::Ok;
}

Status DomainRecorder::bind_action(int32_t primitive, std::string_view action_id) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    if (!is_primitive(primitive)) {
        return fail(Status::Argument, ArgumentKind::Element);
    }
    std::string id;
    if (require_name(action_id, ArgumentKind::ActionId, id) != Status::Ok) {
        return error_.code;
    }
    PrimitiveDeclaration& declaration = primitives_[static_cast<std::size_t>(primitive)];
    if (declaration.action_id.has_value()) {
        fail(Status::InvalidOperation);
        error_.message = "Primitive " + quoted(declaration.name) + " already has an action";
        return Status::InvalidOperation;
    }
    declaration.action_id = std::move(id);
    return Status::Ok;
}

Status DomainRecorder::primitive_condition(int32_t primitive, int32_t object) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    return is_primitive(primitive) ? add_reference(primitives_[static_cast<std::size_t>(primitive)].preconditions,
                                                   object, constraints_.size())
                                   : fail(Status::Argument, ArgumentKind::Element);
}

Status DomainRecorder::primitive_condition_named(int32_t primitive, std::string_view constraint_name) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    return is_primitive(primitive) ? add_reference_named(primitives_[static_cast<std::size_t>(primitive)].preconditions,
                                                         constraint_name, ArgumentKind::ConstraintName)
                                   : fail(Status::Argument, ArgumentKind::Element);
}

Status DomainRecorder::primitive_effect(int32_t primitive, int32_t object) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    return is_primitive(primitive)
               ? add_reference(primitives_[static_cast<std::size_t>(primitive)].effects, object, effect_sets_.size())
               : fail(Status::Argument, ArgumentKind::Element);
}

Status DomainRecorder::primitive_effect_named(int32_t primitive, std::string_view effect_set_name) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    return is_primitive(primitive) ? add_reference_named(primitives_[static_cast<std::size_t>(primitive)].effects,
                                                         effect_set_name, ArgumentKind::EffectSetName)
                                   : fail(Status::Argument, ArgumentKind::Element);
}

Status DomainRecorder::build(std::unique_ptr<Domain>& out) {
    if (const Status status = ensure_not_built(); status != Status::Ok) {
        return status;
    }
    built_ = true;
    std::vector<std::string>& problems = problems_;
    problems = pending_problems_;

    const auto derive = [&](std::string_view name, const char* kind) -> std::optional<std::string> {
        std::string segment;
        ErrorInfo ignored;
        if (StableId::from_name(name, segment, ignored) == Status::Ok) {
            return segment;
        }
        problems.push_back(std::string("Cannot derive an ID from ").append(kind).append(" name ") + quoted(name)
                           + "; pass an explicit id");
        return std::nullopt;
    };
    const std::optional<std::string> domain_id = explicit_id_.has_value() ? explicit_id_ : derive(name_, "domain");

    // Libraries: registrations in order, the first of each name kept.
    std::unordered_map<std::string, int32_t> constraint_by_name;
    std::vector<int32_t> constraint_order;
    register_all(constraints_, constraint_registrations_, "constraints", constraint_by_name, constraint_order,
                 problems);
    std::unordered_map<std::string, int32_t> effect_set_by_name;
    std::vector<int32_t> effect_set_order;
    register_all(effect_sets_, effect_set_registrations_, "effect sets", effect_set_by_name, effect_set_order,
                 problems);

    // IDs.
    const auto task_id = [&](const std::optional<std::string>& explicit_id, const std::string& name,
                             const char* kind) -> std::optional<std::string> {
        if (!explicit_id.has_value()) {
            return derive(name, kind);
        }
        if (!StableId::is_valid_task_id(*explicit_id)) {
            problems.push_back("Invalid task ID " + quoted(*explicit_id)
                               + ": expected lowercase letters, digits and underscores, segments separated by '/'");
            return std::nullopt;
        }
        return explicit_id;
    };
    std::vector<std::optional<std::string>> compound_ids(compounds_.size());
    std::unordered_set<std::string> seen;
    for (std::size_t c = 0; c < compounds_.size(); ++c) {
        compound_ids[c] = task_id(compounds_[c].explicit_id, compounds_[c].name, "compound");
        if (compound_ids[c].has_value() && !seen.insert(*compound_ids[c]).second) {
            problems.push_back("Compound ID " + quoted(*compound_ids[c]) + " is declared twice");
        }
    }
    std::vector<std::optional<std::string>> primitive_ids(primitives_.size());
    seen.clear();
    for (std::size_t p = 0; p < primitives_.size(); ++p) {
        primitive_ids[p] = task_id(primitives_[p].explicit_id, primitives_[p].name, "primitive");
        if (primitive_ids[p].has_value() && !seen.insert(*primitive_ids[p]).second) {
            problems.push_back("Primitive " + quoted(*primitive_ids[p])
                               + " is declared twice; use UsePrimitive to reuse it");
        }
    }
    std::vector<std::optional<std::string>> method_ids(methods_.size());
    seen.clear();
    for (std::size_t c = 0; c < compounds_.size(); ++c) {
        for (const int32_t m : compounds_[c].methods) {
            const MethodDeclaration& method = methods_[static_cast<std::size_t>(m)];
            std::optional<std::string> id;
            if (method.explicit_id.has_value()) {
                if (StableId::is_valid_method_id(*method.explicit_id)) {
                    id = method.explicit_id;
                } else {
                    problems.push_back("Invalid method ID " + quoted(*method.explicit_id)
                                       + ": expected compound.method in lowercase letters, digits and underscores");
                }
            } else {
                const std::optional<std::string> segment = derive(method.name, "method");
                if (segment.has_value() && compound_ids[c].has_value()) {
                    id = *compound_ids[c] + "." + *segment;
                }
            }
            method_ids[static_cast<std::size_t>(m)] = id;
            if (id.has_value() && !seen.insert(*id).second) {
                problems.push_back("Method ID " + quoted(*id) + " is declared twice");
            }
        }
    }

    // Definition indices of the included elements follow the local ones.
    std::vector<std::size_t> primitive_base(includes_.size());
    std::vector<std::size_t> method_base(includes_.size());
    std::vector<std::size_t> compound_base(includes_.size());
    std::size_t primitive_count = primitives_.size();
    std::size_t method_count = methods_.size();
    std::size_t compound_count = compounds_.size();
    for (std::size_t i = 0; i < includes_.size(); ++i) {
        primitive_base[i] = primitive_count;
        method_base[i] = method_count;
        compound_base[i] = compound_count;
        primitive_count += includes_[i].primitives.size();
        method_count += includes_[i].methods.size();
        compound_count += includes_[i].compounds.size();
    }

    // References.
    std::vector<Candidate> compound_candidates;
    for (std::size_t c = 0; c < compounds_.size(); ++c) {
        if (compound_ids[c].has_value()) {
            compound_candidates.push_back(Candidate{compounds_[c].name, *compound_ids[c], static_cast<int32_t>(c)});
        }
    }
    std::vector<Candidate> primitive_candidates;
    for (std::size_t p = 0; p < primitives_.size(); ++p) {
        if (primitive_ids[p].has_value()) {
            primitive_candidates.push_back(Candidate{primitives_[p].name, *primitive_ids[p], static_cast<int32_t>(p)});
        }
    }
    for (std::size_t i = 0; i < includes_.size(); ++i) {
        for (std::size_t c = 0; c < includes_[i].compounds.size(); ++c) {
            compound_candidates.push_back(Candidate{includes_[i].compounds[c].name, includes_[i].compounds[c].id,
                                                    static_cast<int32_t>(compound_base[i] + c)});
        }
    }
    for (std::size_t i = 0; i < includes_.size(); ++i) {
        for (std::size_t p = 0; p < includes_[i].primitives.size(); ++p) {
            primitive_candidates.push_back(Candidate{includes_[i].primitives[p].name, includes_[i].primitives[p].id,
                                                     static_cast<int32_t>(primitive_base[i] + p)});
        }
    }
    const auto find = [&](const std::vector<Candidate>& candidates, const std::string& text, const char* verb,
                          const std::string& label, const char* unknown) -> int32_t {
        std::vector<const Candidate*> by_name;
        for (const Candidate& candidate : candidates) {
            if (candidate.name == text) {
                by_name.push_back(&candidate);
            }
        }
        if (by_name.size() > 1) {
            std::string ids;
            for (std::size_t k = 0; k < by_name.size(); ++k) {
                ids.append(k > 0 ? ", " : "").append(by_name[k]->id);
            }
            problems.push_back(std::string(verb) + " " + quoted(text) + " in method " + quoted(label)
                               + " is ambiguous: " + ids);
            return -1;
        }
        if (by_name.size() == 1) {
            return by_name[0]->index;
        }
        for (const Candidate& candidate : candidates) {
            if (candidate.id == text) {
                return candidate.index;
            }
        }
        problems.push_back("Method " + quoted(label) + " " + unknown + " " + quoted(text));
        return -1;
    };
    const auto check_names = [&](const std::vector<Reference>& references, const char* kind, const std::string& label) {
        for (const Reference& reference : references) {
            if (reference.object < 0 && constraint_by_name.count(reference.name) == 0) {
                problems.push_back(std::string(kind) + " " + quoted(label) + " references unknown constraint "
                                   + quoted(reference.name));
            }
        }
    };
    std::vector<std::vector<int32_t>> resolved(methods_.size());
    for (const CompoundDeclaration& compound : compounds_) {
        for (const int32_t m : compound.methods) {
            const MethodDeclaration& method = methods_[static_cast<std::size_t>(m)];
            const std::string label = method_ids[static_cast<std::size_t>(m)].value_or(method.name);
            std::vector<int32_t>& targets = resolved[static_cast<std::size_t>(m)];
            for (const Subtask& subtask : method.subtasks) {
                if (subtask.kind == SubtaskKind::Call) {
                    targets.push_back(find(compound_candidates, subtask.name, "Call", label, "calls unknown compound"));
                } else if (subtask.kind == SubtaskKind::UsePrimitive) {
                    targets.push_back(
                        find(primitive_candidates, subtask.name, "UsePrimitive", label, "uses unknown primitive"));
                } else {
                    targets.push_back(subtask.primitive);
                }
            }
            check_names(method.preconditions, "Method", label);
            check_names(method.invariants, "Method", label);
        }
    }
    for (std::size_t p = 0; p < primitives_.size(); ++p) {
        const std::string label = primitive_ids[p].value_or(primitives_[p].name);
        check_names(primitives_[p].preconditions, "Primitive", label);
        for (const Reference& effect : primitives_[p].effects) {
            if (effect.object < 0 && effect_set_by_name.count(effect.name) == 0) {
                problems.push_back("Primitive " + quoted(label) + " references unknown effect set "
                                   + quoted(effect.name));
            }
        }
    }
    if (!problems.empty()) {
        fail(Status::Definition);
        error_.message = format_problems(problems);
        return Status::Definition;
    }

    // The objects, then the domain.
    const auto constraint_objects = [&](const std::vector<Reference>& references) {
        std::vector<int32_t> objects;
        for (const Reference& reference : references) {
            objects.push_back(reference.object >= 0 ? reference.object : constraint_by_name[reference.name]);
        }
        return objects;
    };
    DomainDefinition definition;
    definition.id = *domain_id;
    definition.name = name_;
    definition.constraint_library = constraint_order;
    definition.effect_set_library = effect_set_order;
    for (std::size_t p = 0; p < primitives_.size(); ++p) {
        PrimitiveDefinition primitive;
        primitive.id = *primitive_ids[p];
        primitive.name = primitives_[p].name;
        primitive.action_id = primitives_[p].action_id;
        primitive.preconditions = constraint_objects(primitives_[p].preconditions);
        for (const Reference& effect : primitives_[p].effects) {
            primitive.effect_sets.push_back(effect.object >= 0 ? effect.object : effect_set_by_name[effect.name]);
        }
        definition.primitives.push_back(std::move(primitive));
    }
    for (std::size_t m = 0; m < methods_.size(); ++m) {
        MethodDefinition method;
        method.id = *method_ids[m];
        method.name = methods_[m].name;
        method.preconditions = constraint_objects(methods_[m].preconditions);
        method.invariants = constraint_objects(methods_[m].invariants);
        for (std::size_t k = 0; k < methods_[m].subtasks.size(); ++k) {
            const TaskKind kind =
                methods_[m].subtasks[k].kind == SubtaskKind::Call ? TaskKind::Compound : TaskKind::Primitive;
            method.subtasks.push_back(TaskRef{kind, resolved[m][k]});
        }
        definition.methods.push_back(std::move(method));
    }
    for (std::size_t c = 0; c < compounds_.size(); ++c) {
        definition.compounds.push_back(
            CompoundDefinition{*compound_ids[c], compounds_[c].name, compounds_[c].is_behavior, compounds_[c].methods});
        definition.declared.push_back(static_cast<int32_t>(c));
    }
    for (std::size_t i = 0; i < includes_.size(); ++i) {
        for (PrimitiveDefinition& primitive : includes_[i].primitives) {
            definition.primitives.push_back(std::move(primitive));
        }
        for (MethodDefinition& method : includes_[i].methods) {
            for (TaskRef& subtask : method.subtasks) {
                subtask.index +=
                    static_cast<int32_t>(subtask.kind == TaskKind::Compound ? compound_base[i] : primitive_base[i]);
            }
            definition.methods.push_back(std::move(method));
        }
        for (CompoundDefinition& compound : includes_[i].compounds) {
            for (int32_t& method : compound.methods) {
                method += static_cast<int32_t>(method_base[i]);
            }
            definition.declared.push_back(static_cast<int32_t>(definition.compounds.size()));
            definition.compounds.push_back(std::move(compound));
        }
    }
    definition.constraints = std::move(constraints_);
    definition.effect_sets = std::move(effect_sets_);
    definition.symbols = std::move(symbols_);
    const Status status = Domain::create(std::move(definition), out, problems);
    if (status != Status::Ok) {
        fail(status);
        error_.message = status == Status::Definition ? format_problems(problems) : std::string();
    }
    return status;
}

DomainBuilder::DomainBuilder(std::string_view name, std::optional<std::string_view> id) : recorder_(name, id) {
    if (recorder_.status() != Status::Ok) {
        error_ = recorder_.last_error();
    }
}

bool DomainBuilder::keep(Status status) {
    if (failed()) {
        return false;
    }
    if (status != Status::Ok) {
        error_ = recorder_.last_error();
        return false;
    }
    return true;
}

KeyId DomainBuilder::key(std::string_view name) {
    KeyId key = 0;
    if (!failed()) {
        keep(recorder_.intern_key(name, key));
    }
    return key;
}

Value DomainBuilder::text(std::string_view literal) {
    StringId id = 0;
    if (!failed()) {
        keep(recorder_.intern_string(literal, id));
    }
    return Value::from_string(id);
}

DomainBuilder& DomainBuilder::add_constraint(const Constraint& constraint) {
    int32_t object = -1;
    ConstraintId ignored = -1;
    if (!failed() && keep(recorder_.new_constraint(constraint, object))) {
        keep(recorder_.register_constraint(object, ignored));
    }
    return *this;
}

DomainBuilder& DomainBuilder::add_effect_set(const EffectSet& effect_set) {
    int32_t object = -1;
    EffectSetId ignored = -1;
    if (!failed() && keep(recorder_.new_effect_set(effect_set, object))) {
        keep(recorder_.register_effect_set(object, ignored));
    }
    return *this;
}

CompoundBuilder DomainBuilder::compound(std::string_view name, std::optional<std::string_view> id) {
    int32_t index = -1;
    if (!failed()) {
        keep(recorder_.declare_compound(name, id, index));
    }
    return CompoundBuilder(*this, index);
}

DomainBuilder& DomainBuilder::include(const Domain& other) {
    if (!failed()) {
        keep(recorder_.include(other));
    }
    return *this;
}

Status DomainBuilder::build(std::unique_ptr<Domain>& out) {
    if (failed()) {
        return error_.code;
    }
    const Status status = recorder_.build(out);
    if (status != Status::Ok) {
        error_ = recorder_.last_error();
    }
    return status;
}

CompoundBuilder& CompoundBuilder::behavior() {
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().set_behavior(index_));
    }
    return *this;
}

MethodBuilder CompoundBuilder::method(std::string_view name, std::optional<std::string_view> id) {
    int32_t method = -1;
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().declare_method(index_, name, id, method));
    }
    return MethodBuilder(*owner_, index_, method);
}

DomainBuilder& CompoundBuilder::end() {
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().ensure_not_built());
    }
    return *owner_;
}

MethodBuilder& MethodBuilder::condition(const Constraint& constraint) {
    int32_t object = -1;
    if (!owner_->failed() && owner_->keep(owner_->recorder().new_constraint(constraint, object))) {
        owner_->keep(owner_->recorder().method_condition(index_, object));
    }
    return *this;
}

MethodBuilder& MethodBuilder::condition(std::string_view constraint_name) {
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().method_condition_named(index_, constraint_name));
    }
    return *this;
}

MethodBuilder& MethodBuilder::invariant(const Constraint& constraint) {
    int32_t object = -1;
    if (!owner_->failed() && owner_->keep(owner_->recorder().new_constraint(constraint, object))) {
        owner_->keep(owner_->recorder().method_invariant(index_, object));
    }
    return *this;
}

MethodBuilder& MethodBuilder::invariant(std::string_view constraint_name) {
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().method_invariant_named(index_, constraint_name));
    }
    return *this;
}

PrimitiveBuilder MethodBuilder::action(std::string_view name, std::optional<std::string_view> id) {
    int32_t primitive = -1;
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().declare_action(index_, name, id, primitive));
    }
    return PrimitiveBuilder(*owner_, compound_, index_, primitive);
}

MethodBuilder& MethodBuilder::use_primitive(std::string_view name_or_id) {
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().use_primitive(index_, name_or_id));
    }
    return *this;
}

MethodBuilder& MethodBuilder::call(std::string_view compound_name_or_id) {
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().call(index_, compound_name_or_id));
    }
    return *this;
}

CompoundBuilder MethodBuilder::end() {
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().ensure_not_built());
    }
    return CompoundBuilder(*owner_, compound_);
}

PrimitiveBuilder& PrimitiveBuilder::do_action(std::string_view action_id) {
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().bind_action(index_, action_id));
    }
    return *this;
}

PrimitiveBuilder& PrimitiveBuilder::condition(const Constraint& constraint) {
    int32_t object = -1;
    if (!owner_->failed() && owner_->keep(owner_->recorder().new_constraint(constraint, object))) {
        owner_->keep(owner_->recorder().primitive_condition(index_, object));
    }
    return *this;
}

PrimitiveBuilder& PrimitiveBuilder::condition(std::string_view constraint_name) {
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().primitive_condition_named(index_, constraint_name));
    }
    return *this;
}

PrimitiveBuilder& PrimitiveBuilder::effect(const EffectSet& effect_set) {
    int32_t object = -1;
    if (!owner_->failed() && owner_->keep(owner_->recorder().new_effect_set(effect_set, object))) {
        owner_->keep(owner_->recorder().primitive_effect(index_, object));
    }
    return *this;
}

PrimitiveBuilder& PrimitiveBuilder::effect(std::string_view effect_set_name) {
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().primitive_effect_named(index_, effect_set_name));
    }
    return *this;
}

MethodBuilder PrimitiveBuilder::end() {
    if (!owner_->failed()) {
        owner_->keep(owner_->recorder().ensure_not_built());
    }
    return MethodBuilder(*owner_, compound_, method_);
}

}  // namespace htn
