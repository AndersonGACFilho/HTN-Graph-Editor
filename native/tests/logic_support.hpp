// Helpers shared by the condition, constraint, effect and effect set tests: building data
// constraints and effect sets that must succeed, and free logic written in C++.
#pragma once

#include <cstdint>
#include <memory>
#include <optional>
#include <string_view>
#include <utility>

#include "htn/conditions.hpp"
#include "htn/constraints.hpp"
#include "htn/effects.hpp"
#include "htn/status.hpp"
#include "htn/world_state.hpp"

namespace htn_test {

/** A condition that must be valid. */
inline htn::Condition condition(const htn::Symbols& symbols, htn::KeyId key, htn::ConditionOp op,
                                const htn::Value& expected) {
    htn::Condition out;
    htn::ErrorInfo error;
    htn::make_condition(symbols, key, static_cast<int32_t>(op), expected, out, error);
    return out;
}

/** An effect that must be valid. */
inline htn::Effect effect(const htn::Symbols& symbols, htn::KeyId key, htn::EffectOp op, const htn::Value& operand,
                          const std::optional<htn::Value>& default_value = std::nullopt) {
    htn::Effect out;
    htn::ErrorInfo error;
    htn::make_effect(symbols, key, static_cast<int32_t>(op), operand, default_value, out, error);
    return out;
}

/** A data constraint named `name` from a builder that must be valid (C# Constraint.Named). */
inline htn::Constraint named(std::string_view name, const htn::ConditionListBuilder& builder) {
    htn::Constraint out;
    htn::ErrorInfo error;
    htn::Constraint::make(name, builder, out, error);
    return out;
}

/** A data effect set named `name` from a builder that must be valid (C# EffectSet.Named). */
inline htn::EffectSet named(std::string_view name, htn::EffectType type, const htn::EffectListBuilder& builder) {
    htn::EffectSet out;
    htn::ErrorInfo error;
    htn::EffectSet::make(name, static_cast<int32_t>(type), builder, out, error);
    return out;
}

/** Constraint logic that returns a fixed answer and counts its calls; equal to another with the same answer. */
class FixedCheck final : public htn::ConstraintLogic {
public:
    explicit FixedCheck(int32_t result, int* calls = nullptr) : result_(result), calls_(calls) {}

    int32_t check(const htn::WorldState&, void*) const override {
        if (calls_ != nullptr) {
            ++*calls_;
        }
        return result_;
    }

    bool equals(const htn::ConstraintLogic& other) const override { return &other == this; }

private:
    int32_t result_;
    int* calls_;
};

/** Constraint logic standing for a capturing lambda or a configured class: equal when the threshold is. */
class BelowCheck final : public htn::ConstraintLogic {
public:
    BelowCheck(htn::KeyId key, double threshold) : key_(key), threshold_(threshold) {}

    int32_t check(const htn::WorldState& state, void*) const override {
        const htn::Value* value = state.find(key_);
        return value != nullptr && value->is_number() && value->to_double() < threshold_ ? 1 : 0;
    }

    bool equals(const htn::ConstraintLogic& other) const override {
        const auto* same = dynamic_cast<const BelowCheck*>(&other);
        return same != nullptr && same->key_ == key_ && same->threshold_ == threshold_;
    }

private:
    htn::KeyId key_;
    double threshold_;
};

/** Effect logic writing `key = true`; equal to another for the same key. */
class SetsTrue final : public htn::EffectLogic {
public:
    explicit SetsTrue(htn::KeyId key) : key_(key) {}

    int32_t apply(htn::WorldState& state, void*) const override {
        state.set(key_, htn::Value::from_bool(true));
        return 0;
    }

    bool equals(const htn::EffectLogic& other) const override {
        const auto* same = dynamic_cast<const SetsTrue*>(&other);
        return same != nullptr && same->key_ == key_;
    }

private:
    htn::KeyId key_;
};

/** A free-logic constraint of a lambda that must be valid. */
inline htn::Constraint custom(std::string_view name, std::shared_ptr<const htn::ConstraintLogic> logic,
                              std::string_view file = "", int32_t line = 0) {
    htn::Constraint out;
    htn::ErrorInfo error;
    htn::Constraint::make_opaque(name, std::move(logic), htn::FreeLogicKind::Lambda, file, line, out, error);
    return out;
}

/** A free-logic effect set of a lambda that must be valid. */
inline htn::EffectSet custom(std::string_view name, htn::EffectType type, std::shared_ptr<const htn::EffectLogic> logic,
                             std::string_view file = "", int32_t line = 0) {
    htn::EffectSet out;
    htn::ErrorInfo error;
    htn::EffectSet::make_opaque(name, static_cast<int32_t>(type), std::move(logic), htn::FreeLogicKind::Lambda, file,
                                line, out, error);
    return out;
}

/** A library holding `constraints` in order (ids 0, 1, ...). */
template <typename... Constraints>
htn::ConstraintLibrary library_of(Constraints... constraints) {
    htn::ConstraintLibrary library;
    htn::ConstraintId id = -1;
    htn::ErrorInfo error;
    (library.add(std::move(constraints), id, error), ...);
    return library;
}

}  // namespace htn_test
