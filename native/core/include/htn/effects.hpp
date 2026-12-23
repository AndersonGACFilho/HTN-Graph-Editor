// Data effects, their list builder, named effect sets (data or free logic) and their library
// (C# Effect, EffectListBuilder, EffectType, EffectSet and EffectLibrary, #10 and #59).
#pragma once

#include <cstdint>
#include <memory>
#include <optional>
#include <span>
#include <string>
#include <string_view>
#include <unordered_map>
#include <vector>

#include "htn/api.hpp"
#include "htn/free_logic.hpp"
#include "htn/operators.hpp"
#include "htn/status.hpp"
#include "htn/string_pool.hpp"
#include "htn/value.hpp"
#include "htn/world_state.hpp"

namespace htn {

/**
 * Immutable change `key op= operand`; arithmetic on a missing key starts from `default_value` when
 * `has_default`, or fails. Create it with make_effect.
 */
struct Effect {
    KeyId key = -1;
    EffectOp op = EffectOp::Set;
    Value operand;
    bool has_default = false;
    Value default_value;
};

/**
 * Creates an effect as the C# Effect constructor does (#10 rules 1 to 4), in its order: an operator
 * outside the enum is Argument (ArgumentKind::Operator, the value in ErrorInfo::op,
 * `Invalid effect operator`); `=` with a default is Argument (ArgumentKind::Default,
 * `Operator '=' does not use a Default (key '<key>').`); `not` with a non-Bool default is Type
 * (`Operator 'not' requires a Bool default for key '<key>'. Got <Kind>.`); an arithmetic operator
 * with a non-number operand or default is Type (`Operator '<sym>' requires a numeric value for key
 * '<key>'. Got <Kind>.`); `/`, `%` and `//` with a zero operand are Argument (ArgumentKind::Value,
 * `Operator '<sym>' on key '<key>' would divide by zero.`). A key `symbols` do not know is Argument
 * (ArgumentKind::Key), a String that is not one of their literals Argument (ArgumentKind::Value or
 * Default).
 */
HTN_CORE_API Status make_effect(const Symbols& symbols, KeyId key, int32_t op, const Value& operand,
                                const std::optional<Value>& default_value, Effect& out, ErrorInfo& error);

/** Same key, operator, operand and default, strictly equal (C# Effect.Equals). */
HTN_CORE_API bool equals(const Effect& left, const Effect& right);

/**
 * Appends `HasC = true`, `Ammo - 1`, `Ammo - 1 (default 10)`, `not WeaponReady`, `Gold // 2`, String
 * literals in double quotes (C# Effect.ToString).
 */
HTN_CORE_API void append_text(std::string& out, const Effect& effect, const Symbols& symbols);

/**
 * Applies an effect (C# Effect.Apply, #10 rule 6): `=` writes the operand; any other operator reads
 * the present value, else the default, else fails with MissingKey (`Cannot apply operator '<sym>'
 * to missing world state key '<key>' without a Default.`); the result is written with set(). Type
 * errors carry the world value message prefixed with `Effect '<effect>': `; DivideByZero and
 * Overflow keep theirs. Nothing is written on failure. Allocates nothing unless it fails.
 */
HTN_CORE_API Status apply(const Effect& effect, WorldState& state, ErrorInfo& error);

/**
 * Builds an effect list, one method per operator (C# EffectListBuilder, #10 rule 13). Each call
 * creates its effect at once; the first failure is kept (status(), error()) and every later call is
 * ignored.
 */
class HTN_CORE_API EffectListBuilder {
public:
    /** An empty builder over the keys and literals of `symbols`, which must outlive it. */
    explicit EffectListBuilder(const Symbols& symbols) : symbols_(&symbols) {}

    /** Adds `key = value`. */
    EffectListBuilder& set(KeyId key, const Value& value) { return append(key, EffectOp::Set, value); }

    /** Adds `key + value`. */
    EffectListBuilder& add(KeyId key, const Value& value, const std::optional<Value>& default_value = std::nullopt) {
        return append(key, EffectOp::Add, value, default_value);
    }

    /** Adds `key - value`. */
    EffectListBuilder& subtract(KeyId key, const Value& value,
                                const std::optional<Value>& default_value = std::nullopt) {
        return append(key, EffectOp::Subtract, value, default_value);
    }

    /** Adds `key * value`. */
    EffectListBuilder& multiply(KeyId key, const Value& value,
                                const std::optional<Value>& default_value = std::nullopt) {
        return append(key, EffectOp::Multiply, value, default_value);
    }

    /** Adds `key / value`. */
    EffectListBuilder& divide(KeyId key, const Value& value, const std::optional<Value>& default_value = std::nullopt) {
        return append(key, EffectOp::Divide, value, default_value);
    }

    /** Adds `key % value`. */
    EffectListBuilder& modulo(KeyId key, const Value& value, const std::optional<Value>& default_value = std::nullopt) {
        return append(key, EffectOp::Modulo, value, default_value);
    }

    /** Adds `key ** value`. */
    EffectListBuilder& power(KeyId key, const Value& value, const std::optional<Value>& default_value = std::nullopt) {
        return append(key, EffectOp::Power, value, default_value);
    }

    /** Adds `key // value`. */
    EffectListBuilder& floor_divide(KeyId key, const Value& value,
                                    const std::optional<Value>& default_value = std::nullopt) {
        return append(key, EffectOp::FloorDivide, value, default_value);
    }

    /** Adds `not key` (C# Not). */
    EffectListBuilder& negate(KeyId key, const std::optional<Value>& default_value = std::nullopt) {
        return append(key, EffectOp::Not, Value(), default_value);
    }

    /** Adds an effect (make_effect). */
    EffectListBuilder& append(KeyId key, EffectOp op, const Value& operand,
                              const std::optional<Value>& default_value = std::nullopt) {
        return append(key, static_cast<int32_t>(op), operand, default_value);
    }

    /** Adds an effect for an operator code, which may lie outside the enum (make_effect). */
    EffectListBuilder& append(KeyId key, int32_t op, const Value& operand, const std::optional<Value>& default_value);

    /** Adds an existing effect (checked as make_effect does). */
    EffectListBuilder& add_effect(const Effect& effect);

    /** Ok, or the status of the first failed call. */
    Status status() const { return error_.code; }

    /** Details of the first failed call. */
    const ErrorInfo& error() const { return error_; }

    /** The effects added so far, in order. */
    const std::vector<Effect>& effects() const { return effects_; }

    /** Snapshot of the effects added so far; later additions do not change it. */
    std::vector<Effect> to_list() const { return effects_; }

private:
    const Symbols* symbols_;
    std::vector<Effect> effects_;
    ErrorInfo error_;
};

/** When an effect set applies. Values equal the C ABI's HTN_EFFECT_TYPE_* codes and C# EffectType. */
enum class EffectType : int32_t {
    /** Only to the planner's simulated state. */
    PlanOnly = 0,
    /** To the simulated state and, when the action succeeds, to the agent's blackboard. */
    PlanAndExecute = 1,
};

/** True when `type` is an EffectType. */
HTN_CORE_API bool is_effect_type(int32_t type);

/** Dense id of an effect set in a library. */
using EffectSetId = int32_t;

/**
 * Free logic of an opaque effect set, written by the engine user. apply() writes the state only
 * through WorldState::set (so trials undo it) and returns 0, or a negative code to abort (reported
 * as Status::Callback with the code in ErrorInfo::a). It must not open or close trials. Shared
 * read-only by every user of the domain.
 */
class EffectLogic {
public:
    virtual ~EffectLogic() = default;

    /** Changes `state`. */
    virtual int32_t apply(WorldState& state, void* context) const = 0;

    /** True when `other` is the same logic (C#: the same delegate, or equal class instances). */
    virtual bool equals(const EffectLogic& other) const = 0;
};

/** Immutable named group of effects applied in order, or a named piece of free logic. */
class HTN_CORE_API EffectSet {
public:
    /** An unnamed plan-only data set with no effect; assign a set made by make*() to it. */
    EffectSet() = default;

    /**
     * A data set (C# `new EffectSet(name, type, effects)`), in the C# order: a blank name is Argument
     * (ArgumentKind::Name, `Effect set name must not be empty`); a type outside the enum is Argument
     * (ArgumentKind::Type, the value in ErrorInfo::a, `Invalid effect type`). The name is trimmed.
     */
    static Status make(std::string_view name, int32_t type, std::span<const Effect> effects, EffectSet& out,
                       ErrorInfo& error);

    /** A data set from a builder (C# EffectSet.Named): the builder's first failure, then make(). */
    static Status make(std::string_view name, int32_t type, const EffectListBuilder& builder, EffectSet& out,
                       ErrorInfo& error);

    /**
     * A free-logic set (C# EffectSet.Custom for a lambda, EffectSet.FromClass for a class): `origin`
     * is the source file of a lambda or the full type name of a class. Checks in the C# order: a blank
     * name (lambda: ArgumentKind::Name, `Effect set name must not be empty`; class:
     * ArgumentKind::Logic, `Effect set class '<type>' has an empty Name`), the type, a null `logic`
     * (Argument), then a negative line of a lambda.
     */
    static Status make_opaque(std::string_view name, int32_t type, std::shared_ptr<const EffectLogic> logic,
                              FreeLogicKind kind, std::string_view origin, int32_t source_line, EffectSet& out,
                              ErrorInfo& error);

    /** Name, trimmed. */
    const std::string& name() const { return name_; }

    /** When the set applies. */
    EffectType type() const { return type_; }

    /** True when the set also applies at execution (PlanAndExecute). */
    bool applies_at_execution() const { return type_ == EffectType::PlanAndExecute; }

    /** Effects in application order; empty for free logic. */
    std::span<const Effect> effects() const { return effects_; }

    /** True for free logic, whose effects are not visible as data. */
    bool is_opaque() const { return logic_ != nullptr; }

    /** Where the free logic lives; meaningful only when is_opaque(). */
    const FreeLogicOrigin& origin() const { return origin_; }

    /** The free logic; nullptr for a data set. */
    const EffectLogic* logic() const { return logic_.get(); }

    /**
     * Applies every effect in order, each reading the state the previous one left; not atomic: the
     * effects before a failing one stay written (#10 rule 9). For free logic (#59 rule 10), the
     * state's trial depth is read before and after the call; a negative answer is Callback (code in
     * ErrorInfo::a), a changed depth InvalidOperation (`Free-logic effect set '<name>' (<origin>)
     * changed the trial depth from <before> to <after>; effects must not open or close trials.`).
     * Allocates nothing unless it fails.
     */
    Status apply(WorldState& state, void* context, ErrorInfo& error) const;

    /**
     * Same name, type and equal effects in the same order; for free logic, same name, type, origin
     * and equal logic. Free logic never equals data.
     */
    bool equals(const EffectSet& other) const;

    /**
     * A copy named `name` (trimmed, not blank) with the same type and the same effects or the same
     * free logic and origin (C# WithName, used by Include); a data set takes `effects` instead of its
     * own (the same effects over other symbols).
     */
    EffectSet with_name(std::string_view name, std::vector<Effect> effects) const;

private:
    std::string name_;
    EffectType type_ = EffectType::PlanOnly;
    std::vector<Effect> effects_;
    std::shared_ptr<const EffectLogic> logic_;
    FreeLogicOrigin origin_;
};

/**
 * Effect sets addressable by name (C# EffectLibrary, #10 rule 14): ordinal names, order of addition
 * kept, a repeated name rejected even when the sets are equal. Ids are 0 to size() - 1.
 */
class HTN_CORE_API EffectLibrary {
public:
    /**
     * Adds a set: Ok, or Argument (ArgumentKind::Library, GroupKind::EffectSet with group -1,
     * `Duplicate effect set name '<name>'`).
     */
    Status add(EffectSet effect_set, EffectSetId& out, ErrorInfo& error);

    /** Number of sets. */
    int32_t size() const { return static_cast<int32_t>(effect_sets_.size()); }

    /** True when `id` names a set of the library. */
    bool contains(EffectSetId id) const { return id >= 0 && id < size(); }

    /** The set of a valid id. */
    const EffectSet& at(EffectSetId id) const { return effect_sets_[static_cast<std::size_t>(id)]; }

    /** The id of the set named `name`, or -1. */
    EffectSetId find(std::string_view name) const;

    /** The id of the set named `name`: Ok, or NotFound (`No effect set named '<name>'`). */
    Status get(std::string_view name, EffectSetId& out, ErrorInfo& error) const;

    /**
     * Applies the set `id` (EffectSet::apply); an id the library does not hold is Argument. A failure
     * names the set in ErrorInfo::group.
     */
    Status apply(EffectSetId id, WorldState& state, void* context, ErrorInfo& error) const;

private:
    std::vector<EffectSet> effect_sets_;
    std::unordered_map<std::string, EffectSetId> by_name_;
};

}  // namespace htn
