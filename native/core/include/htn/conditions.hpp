// Data conditions and effects, and the free-logic precondition interface.
#pragma once

#include <cstdint>

#include "htn/status.hpp"
#include "htn/value.hpp"
#include "htn/world_state.hpp"

namespace htn {

/** Condition operator. Values equal the C ABI's HTN_COND_* codes and C# ConditionOperator. */
enum class ConditionOp : int32_t {
    Equal = 0,
    NotEqual = 1,
    Greater = 2,
    Less = 3,
    GreaterOrEqual = 4,
    LessOrEqual = 5,
};

/** Effect operator. Values equal the C ABI's HTN_EFFECT_* codes and C# EffectOperator. */
enum class EffectOp : int32_t {
    Set = 0,
    Add = 1,
    Subtract = 2,
};

/** `key op expected`; a missing key fails the condition. */
struct Condition {
    KeyId key = -1;
    ConditionOp op = ConditionOp::Equal;
    Value expected;
};

/** `key op= operand`; arithmetic on a missing key starts from `default_value` or fails. */
struct Effect {
    KeyId key = -1;
    EffectOp op = EffectOp::Set;
    Value operand;
    bool has_default = false;
    Value default_value;
};

/**
 * Free logic: a precondition written by the engine user. check() returns 1 when satisfied,
 * 0 when not, and a negative code to abort planning (reported as Status::Callback).
 * It must only read the state. `context` is the pointer the caller passed to the plan call.
 */
class FreeLogic {
public:
    virtual ~FreeLogic() = default;

    /** Evaluates the precondition against the simulated state. */
    virtual int32_t check(const WorldState& state, void* context) const = 0;
};

/** True when a condition operator is defined. */
bool is_condition_op(int32_t op);

/** True when an effect operator is supported by this core. */
bool is_effect_op(int32_t op);

/**
 * Evaluates `condition` on `state`: Ok with `satisfied` set, or Type for an ordering test on a
 * non-number (details in `error`).
 */
Status evaluate(const Condition& condition, const WorldState& state, bool& satisfied, ErrorInfo& error);

/** Applies `effect` to `state`: Ok, MissingKey, Type or Overflow (details in `error`). */
Status apply(const Effect& effect, WorldState& state, ErrorInfo& error);

}  // namespace htn
