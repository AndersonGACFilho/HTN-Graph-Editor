// Condition and effect operators and their spec symbols (=, !=, +, //, not, ...).
#pragma once

#include <cstdint>
#include <string_view>

#include "htn/api.hpp"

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
    Multiply = 3,
    Divide = 4,
    Modulo = 5,
    Power = 6,
    FloorDivide = 7,
    Not = 8,
};

/** True when a condition operator is defined. */
HTN_CORE_API bool is_condition_op(int32_t op);

/** True when an effect operator is defined. */
HTN_CORE_API bool is_effect_op(int32_t op);

/** The spec symbol of a condition operator (=, !=, >, <, >=, <=); empty outside the enum. */
HTN_CORE_API std::string_view to_symbol(ConditionOp op);

/** The spec symbol of an effect operator (=, +, -, *, /, %, **, //, not); empty outside the enum. */
HTN_CORE_API std::string_view to_symbol(EffectOp op);

/** Parses a condition symbol; false (and `out` Equal) for anything else. */
HTN_CORE_API bool try_parse_condition(std::string_view symbol, ConditionOp& out);

/** Parses an effect symbol; false (and `out` Set) for anything else. */
HTN_CORE_API bool try_parse_effect(std::string_view symbol, EffectOp& out);

}  // namespace htn
