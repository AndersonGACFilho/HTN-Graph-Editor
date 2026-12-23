// Building a domain from code (C# DomainBuilder, CompoundBuilder, MethodBuilder, PrimitiveBuilder and
// the internal DomainAssembler, #12). DomainRecorder records declarations call by call, each call
// returning a Status (the C ABI's htn_builder is one); build() derives IDs, resolves references,
// clones included domains, reports every problem at once and creates the Domain. DomainBuilder is the
// fluent form for C++ users over the same recorder, so both build identical domains.
#pragma once

#include <cstdint>
#include <memory>
#include <optional>
#include <string>
#include <string_view>
#include <unordered_map>
#include <unordered_set>
#include <utility>
#include <vector>

#include "htn/api.hpp"
#include "htn/conditions.hpp"
#include "htn/constraints.hpp"
#include "htn/domain.hpp"
#include "htn/effects.hpp"
#include "htn/free_logic.hpp"
#include "htn/status.hpp"
#include "htn/string_pool.hpp"

namespace htn {

/**
 * Records the declarations of one domain and builds it once. Single owner, not thread-safe. Every
 * call returns Ok or a failure with details in last_error() and changes nothing on failure; after
 * build() (successful or not) every call is Frozen (`The builder has already built its domain`).
 *
 * Constraints and effect sets exist as objects (the C# Constraint and EffectSet instances: new_*),
 * which declarations reference, and as the builder's libraries: register_* adds an object (C#
 * AddConstraint; an equal definition under a taken name is kept once, a different one is a build
 * problem), add_* creates one and adds it as a ConstraintLibrary would (a taken name is Argument,
 * `Duplicate constraint name '<name>'`). A library id given by register_* or add_* is final: the
 * built domain's library starts with the registered names in order of first registration.
 *
 * Names are trimmed; a blank one is Argument (`Name must not be blank`, the ArgumentKind naming the C#
 * parameter). Declaration indices (compounds, methods, primitives) count from 0 in call order.
 */
class HTN_CORE_API DomainRecorder {
public:
    /** Starts a domain (C# `new DomainBuilder(name, id)`); `id` is trimmed, or derived from the name when absent. */
    DomainRecorder(std::string_view name, std::optional<std::string_view> id);
    DomainRecorder(const DomainRecorder&) = delete;
    DomainRecorder& operator=(const DomainRecorder&) = delete;
    ~DomainRecorder();

    /** Ok, or Argument when the name given to the constructor is blank (every call then returns it). */
    Status status() const { return initial_.code; }

    /** Interns a key name (any text) and returns its id; interning twice returns the same id. */
    Status intern_key(std::string_view name, KeyId& out);

    /** Interns a String literal and returns its id. */
    Status intern_string(std::string_view text, StringId& out);

    /** Key names and String literals of the domain being built. */
    const Symbols& symbols() const { return symbols_; }

    /** A data constraint object (C# Constraint.Named): the builder's first failure, then the name. */
    Status new_constraint(std::string_view name, const ConditionListBuilder& builder, int32_t& object);

    /** A free-logic constraint object (C# Constraint.Custom or Constraint.FromClass). */
    Status new_opaque_constraint(std::string_view name, std::shared_ptr<const ConstraintLogic> logic,
                                 FreeLogicKind kind, std::string_view origin, int32_t source_line, int32_t& object);

    /** A constraint object made over symbols() (Constraint::make or make_opaque). */
    Status new_constraint(Constraint constraint, int32_t& object);

    /** A data effect set object (C# EffectSet.Named). */
    Status new_effect_set(std::string_view name, int32_t type, const EffectListBuilder& builder, int32_t& object);

    /** A free-logic effect set object (C# EffectSet.Custom or EffectSet.FromClass). */
    Status new_opaque_effect_set(std::string_view name, int32_t type, std::shared_ptr<const EffectLogic> logic,
                                 FreeLogicKind kind, std::string_view origin, int32_t source_line, int32_t& object);

    /** An effect set object made over symbols(). */
    Status new_effect_set(EffectSet effect_set, int32_t& object);

    /** Registers a constraint object for references by name (C# AddConstraint); its library id goes to `library_id`. */
    Status register_constraint(int32_t object, ConstraintId& library_id);

    /** Registers an effect set object (C# AddEffectSet). */
    Status register_effect_set(int32_t object, EffectSetId& library_id);

    /** A data constraint added as a ConstraintLibrary adds it, then registered; its library id. */
    Status add_constraint(std::string_view name, const ConditionListBuilder& builder, ConstraintId& library_id);

    /** A free-logic constraint added as a ConstraintLibrary adds it, then registered. */
    Status add_opaque_constraint(std::string_view name, std::shared_ptr<const ConstraintLogic> logic,
                                 FreeLogicKind kind, std::string_view origin, int32_t source_line,
                                 ConstraintId& library_id);

    /** A data effect set added as an EffectLibrary adds it, then registered. */
    Status add_effect_set(std::string_view name, int32_t type, const EffectListBuilder& builder,
                          EffectSetId& library_id);

    /** A free-logic effect set added as an EffectLibrary adds it, then registered. */
    Status add_opaque_effect_set(std::string_view name, int32_t type, std::shared_ptr<const EffectLogic> logic,
                                 FreeLogicKind kind, std::string_view origin, int32_t source_line,
                                 EffectSetId& library_id);

    /** The registered constraints and effect sets so far (ids as register_* and add_* return them). */
    const ConstraintLibrary& constraint_library() const { return constraint_library_; }
    const EffectLibrary& effect_set_library() const { return effect_set_library_; }

    /** A constraint or effect set object. */
    const Constraint& constraint_object(int32_t object) const { return constraints_[static_cast<std::size_t>(object)]; }
    const EffectSet& effect_set_object(int32_t object) const { return effect_sets_[static_cast<std::size_t>(object)]; }

    /**
     * Includes every element of a built domain under qualified IDs and names (C# Include): cloned now,
     * its constraints and effect sets registered; the same domain (by address) twice is a no-op; two
     * domains with one ID are a build problem. `other` is not modified and need not outlive the call.
     */
    Status include(const Domain& other);

    /** Declares a compound (C# Compound(name, id)). */
    Status declare_compound(std::string_view name, std::optional<std::string_view> id, int32_t& compound);

    /** Tags a compound as a Behavior. */
    Status set_behavior(int32_t compound);

    /** Declares the next method (port) of a compound (C# Method(name, id)). */
    Status declare_method(int32_t compound, std::string_view name, std::optional<std::string_view> id, int32_t& method);

    /** Adds a precondition by object, or by constraint name resolved when building. */
    Status method_condition(int32_t method, int32_t object);
    Status method_condition_named(int32_t method, std::string_view constraint_name);

    /** Adds an invariant by object, or by constraint name. */
    Status method_invariant(int32_t method, int32_t object);
    Status method_invariant_named(int32_t method, std::string_view constraint_name);

    /** Declares a new primitive as the method's next subtask (C# Action(name, id)). */
    Status declare_action(int32_t method, std::string_view name, std::optional<std::string_view> id,
                          int32_t& primitive);

    /** Adds a primitive declared with declare_action or included, by name or ID (C# UsePrimitive). */
    Status use_primitive(int32_t method, std::string_view name_or_id);

    /** Adds a call to a compound of this builder or an included domain, by name or ID (C# Call). */
    Status call(int32_t method, std::string_view compound_name_or_id);

    /**
     * Binds a primitive's action ID (C# Do): trimmed, not blank; a second one is InvalidOperation
     * (`Primitive '<name>' already has an action`).
     */
    Status bind_action(int32_t primitive, std::string_view action_id);

    /** Adds a primitive precondition by object, or by constraint name. */
    Status primitive_condition(int32_t primitive, int32_t object);
    Status primitive_condition_named(int32_t primitive, std::string_view constraint_name);

    /** Adds a primitive effect set by object, or by effect set name. */
    Status primitive_effect(int32_t primitive, int32_t object);
    Status primitive_effect_named(int32_t primitive, std::string_view effect_set_name);

    /**
     * Builds the domain (C# Build): every builder problem in order (include ID clashes, the domain ID,
     * constraint then effect set registrations, compound, primitive and method IDs, then per method its
     * calls, uses and constraint names, then per primitive its constraint and effect set names); with
     * none, the domain is created and its own problems (Domain::create) propagate. Ok, or Definition
     * with problems() and the formatted message in last_error(). Builds once.
     */
    Status build(std::unique_ptr<Domain>& out);

    /** True once build() was called. */
    bool is_built() const { return built_; }

    /** Ok, or the constructor's failure, or Frozen once built (C# EnsureNotBuilt). */
    Status ensure_not_built();

    /**
     * Records a failure found before a call reached the recorder (the C ABI's malformed values): the
     * failure of ensure_not_built() when there is one, otherwise `code` with `argument`. Returns the status.
     */
    Status reject(Status code, ArgumentKind argument);

    /** Problems of the last build() (C# DomainDefinitionException.Problems). */
    const std::vector<std::string>& problems() const { return problems_; }

    /** Details of the last failed call. */
    const ErrorInfo& last_error() const { return error_; }

private:
    struct Reference {
        int32_t object = -1;
        std::string name;
    };

    enum class SubtaskKind { Declared, UsePrimitive, Call };

    struct Subtask {
        SubtaskKind kind = SubtaskKind::Declared;
        int32_t primitive = -1;
        std::string name;
    };

    struct CompoundDeclaration {
        std::string name;
        std::optional<std::string> explicit_id;
        bool is_behavior = false;
        std::vector<int32_t> methods;
    };

    struct MethodDeclaration {
        std::string name;
        std::optional<std::string> explicit_id;
        std::vector<Reference> preconditions;
        std::vector<Reference> invariants;
        std::vector<Subtask> subtasks;
    };

    struct PrimitiveDeclaration {
        std::string name;
        std::optional<std::string> explicit_id;
        std::optional<std::string> action_id;
        std::vector<Reference> preconditions;
        std::vector<Reference> effects;
    };

    struct Included {
        std::vector<PrimitiveDefinition> primitives;
        std::vector<MethodDefinition> methods;
        std::vector<CompoundDefinition> compounds;
    };

    struct Candidate {
        std::string name;
        std::string id;
        int32_t index = -1;
    };

    class Assembly;

    Status fail(Status code, ArgumentKind argument = ArgumentKind::None);
    Status require_name(std::string_view text, ArgumentKind argument, std::string& out);
    bool is_compound(int32_t compound) const;
    bool is_method(int32_t method) const;
    bool is_primitive(int32_t primitive) const;
    Status add_reference(std::vector<Reference>& list, int32_t object, std::size_t pool_size);
    Status add_reference_named(std::vector<Reference>& list, std::string_view name, ArgumentKind argument);
    Status new_object(Constraint constraint, int32_t& object);
    Status new_object(EffectSet effect_set, int32_t& object);
    void register_object(int32_t object, ConstraintId& library_id);
    void register_effect_object(int32_t object, EffectSetId& library_id);
    Status remap(const Domain& other, const Condition& condition, Condition& out);
    Status remap(const Domain& other, const Effect& effect, Effect& out);
    Status remap_value(const Domain& other, const Value& value, Value& out);

    ErrorInfo initial_;
    std::string name_;
    std::optional<std::string> explicit_id_;
    Symbols symbols_;
    std::vector<Constraint> constraints_;
    std::vector<EffectSet> effect_sets_;
    std::vector<int32_t> constraint_registrations_;
    std::vector<int32_t> effect_set_registrations_;
    ConstraintLibrary constraint_library_;
    EffectLibrary effect_set_library_;
    std::vector<CompoundDeclaration> compounds_;
    std::vector<MethodDeclaration> methods_;
    std::vector<PrimitiveDeclaration> primitives_;
    std::vector<Included> includes_;
    std::vector<const Domain*> included_sources_;
    std::unordered_set<std::string> included_ids_;
    std::vector<std::string> pending_problems_;
    std::vector<std::string> problems_;
    ErrorInfo error_;
    bool built_ = false;
};

class DomainBuilder;
class CompoundBuilder;
class MethodBuilder;

/** Declares the action, preconditions and effects of one primitive (C# PrimitiveBuilder). */
class HTN_CORE_API PrimitiveBuilder {
public:
    /** Binds the action by its stable ID (C# Do). */
    PrimitiveBuilder& do_action(std::string_view action_id);

    /** Adds a precondition constraint object. */
    PrimitiveBuilder& condition(const Constraint& constraint);

    /** Adds a precondition by constraint name, resolved when building. */
    PrimitiveBuilder& condition(std::string_view constraint_name);

    /** Defines a named constraint inline (`define(ConditionListBuilder&)`), registers it and adds it. */
    template <typename Define>
    PrimitiveBuilder& condition(std::string_view name, Define&& define);

    /** Adds an effect set object. */
    PrimitiveBuilder& effect(const EffectSet& effect_set);

    /** Adds an effect set by name, resolved when building. */
    PrimitiveBuilder& effect(std::string_view effect_set_name);

    /** Defines a named effect set inline (`define(EffectListBuilder&)`), registers it and adds it. */
    template <typename Define>
    PrimitiveBuilder& effect(std::string_view name, EffectType type, Define&& define);

    /** Returns to the method builder. */
    MethodBuilder end();

    /** Declaration index of the primitive (-1 after a failed declaration). */
    int32_t index() const { return index_; }

private:
    friend class MethodBuilder;
    PrimitiveBuilder(DomainBuilder& owner, int32_t compound, int32_t method, int32_t index)
        : owner_(&owner), compound_(compound), method_(method), index_(index) {}

    DomainBuilder* owner_;
    int32_t compound_;
    int32_t method_;
    int32_t index_;
};

/** Declares the conditions and ordered subtasks of one method (C# MethodBuilder). */
class HTN_CORE_API MethodBuilder {
public:
    /** Adds a precondition constraint object. */
    MethodBuilder& condition(const Constraint& constraint);

    /** Adds a precondition by constraint name, resolved when building. */
    MethodBuilder& condition(std::string_view constraint_name);

    /** Defines a named constraint inline, registers it and adds it as a precondition. */
    template <typename Define>
    MethodBuilder& condition(std::string_view name, Define&& define);

    /** Adds an invariant constraint object. */
    MethodBuilder& invariant(const Constraint& constraint);

    /** Adds an invariant by constraint name, resolved when building. */
    MethodBuilder& invariant(std::string_view constraint_name);

    /** Defines a named constraint inline, registers it and adds it as an invariant. */
    template <typename Define>
    MethodBuilder& invariant(std::string_view name, Define&& define);

    /** Declares a new primitive as the next subtask (C# Action). */
    PrimitiveBuilder action(std::string_view name, std::optional<std::string_view> id = std::nullopt);

    /** Adds a primitive declared elsewhere in the builder or included, by name or ID. */
    MethodBuilder& use_primitive(std::string_view name_or_id);

    /** Adds a call to a compound by name or ID. */
    MethodBuilder& call(std::string_view compound_name_or_id);

    /** Returns to the compound builder. */
    CompoundBuilder end();

    /** Declaration index of the method (-1 after a failed declaration). */
    int32_t index() const { return index_; }

private:
    friend class CompoundBuilder;
    friend class PrimitiveBuilder;
    MethodBuilder(DomainBuilder& owner, int32_t compound, int32_t index)
        : owner_(&owner), compound_(compound), index_(index) {}

    template <typename Define>
    int32_t inline_constraint(std::string_view name, Define&& define);

    DomainBuilder* owner_;
    int32_t compound_;
    int32_t index_;
};

/** Declares the methods of one compound (C# CompoundBuilder). */
class HTN_CORE_API CompoundBuilder {
public:
    /** Tags the compound as a Behavior. */
    CompoundBuilder& behavior();

    /** Declares the next method (port). */
    MethodBuilder method(std::string_view name, std::optional<std::string_view> id = std::nullopt);

    /** Returns to the domain builder. */
    DomainBuilder& end();

    /** Declaration index of the compound (-1 after a failed declaration). */
    int32_t index() const { return index_; }

private:
    friend class DomainBuilder;
    friend class MethodBuilder;
    CompoundBuilder(DomainBuilder& owner, int32_t index) : owner_(&owner), index_(index) {}

    DomainBuilder* owner_;
    int32_t index_;
};

/**
 * Fluent, single-use builder of a domain for C++ code (C# DomainBuilder), over a DomainRecorder. The
 * C# builder throws at the faulty call; this one keeps the first failure (status(), error()), ignores
 * every later call, and build() returns it. A missing end() changes nothing: declarations are
 * recorded when made.
 */
class HTN_CORE_API DomainBuilder {
public:
    /** Starts a domain; `id` defaults to the ID derived from the name. */
    explicit DomainBuilder(std::string_view name, std::optional<std::string_view> id = std::nullopt);

    /** Interns a key (0 when a failure is kept or the pool is full). */
    KeyId key(std::string_view name);

    /** Interns a String literal and returns it as a value. */
    Value text(std::string_view literal);

    /** Registers a constraint for references by name (C# AddConstraint). */
    DomainBuilder& add_constraint(const Constraint& constraint);

    /** Registers an effect set for references by name (C# AddEffectSet). */
    DomainBuilder& add_effect_set(const EffectSet& effect_set);

    /** Declares a compound task. */
    CompoundBuilder compound(std::string_view name, std::optional<std::string_view> id = std::nullopt);

    /** Includes every element of another domain under qualified IDs and names. */
    DomainBuilder& include(const Domain& other);

    /** Resolves every reference and builds the domain; the kept failure, if any, comes first. */
    Status build(std::unique_ptr<Domain>& out);

    /** Ok, or the first failure kept. */
    Status status() const { return error_.code; }

    /** Details of the first failure kept, or of a failed build. */
    const ErrorInfo& error() const { return error_; }

    /** Problems of a failed build. */
    const std::vector<std::string>& problems() const { return recorder_.problems(); }

    /** The underlying recorder. */
    DomainRecorder& recorder() { return recorder_; }

    /** Records the outcome of a recorder call: keeps the first failure. Returns true when it succeeded. */
    bool keep(Status status);

    /** True when a failure is kept (later calls are ignored). */
    bool failed() const { return error_.code != Status::Ok; }

private:
    DomainRecorder recorder_;
    ErrorInfo error_;
};

template <typename Define>
PrimitiveBuilder& PrimitiveBuilder::condition(std::string_view name, Define&& define) {
    if (owner_->failed()) {
        return *this;
    }
    DomainRecorder& recorder = owner_->recorder();
    int32_t object = -1;
    ConstraintId ignored = -1;
    if (owner_->keep(recorder.ensure_not_built())) {
        ConditionListBuilder conditions(recorder.symbols());
        define(conditions);
        if (owner_->keep(recorder.new_constraint(name, conditions, object))
            && owner_->keep(recorder.register_constraint(object, ignored))) {
            owner_->keep(recorder.primitive_condition(index_, object));
        }
    }
    return *this;
}

template <typename Define>
PrimitiveBuilder& PrimitiveBuilder::effect(std::string_view name, EffectType type, Define&& define) {
    if (owner_->failed()) {
        return *this;
    }
    DomainRecorder& recorder = owner_->recorder();
    int32_t object = -1;
    EffectSetId ignored = -1;
    if (owner_->keep(recorder.ensure_not_built())) {
        EffectListBuilder effects(recorder.symbols());
        define(effects);
        if (owner_->keep(recorder.new_effect_set(name, static_cast<int32_t>(type), effects, object))
            && owner_->keep(recorder.register_effect_set(object, ignored))) {
            owner_->keep(recorder.primitive_effect(index_, object));
        }
    }
    return *this;
}

template <typename Define>
int32_t MethodBuilder::inline_constraint(std::string_view name, Define&& define) {
    DomainRecorder& recorder = owner_->recorder();
    int32_t object = -1;
    ConstraintId ignored = -1;
    if (!owner_->keep(recorder.ensure_not_built())) {
        return -1;
    }
    ConditionListBuilder conditions(recorder.symbols());
    define(conditions);
    if (owner_->keep(recorder.new_constraint(name, conditions, object))
        && owner_->keep(recorder.register_constraint(object, ignored))) {
        return object;
    }
    return -1;
}

template <typename Define>
MethodBuilder& MethodBuilder::condition(std::string_view name, Define&& define) {
    if (!owner_->failed()) {
        const int32_t object = inline_constraint(name, std::forward<Define>(define));
        if (object >= 0) {
            owner_->keep(owner_->recorder().method_condition(index_, object));
        }
    }
    return *this;
}

template <typename Define>
MethodBuilder& MethodBuilder::invariant(std::string_view name, Define&& define) {
    if (!owner_->failed()) {
        const int32_t object = inline_constraint(name, std::forward<Define>(define));
        if (object >= 0) {
            owner_->keep(owner_->recorder().method_invariant(index_, object));
        }
    }
    return *this;
}

}  // namespace htn
