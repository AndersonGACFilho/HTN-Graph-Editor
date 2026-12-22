#include "htn/operators.hpp"

#include <array>
#include <cstddef>

namespace htn {
namespace {

// Symbols indexed by operator value, as in C# OperatorSymbols.
constexpr std::array<std::string_view, 6> kConditionSymbols = {"=", "!=", ">", "<", ">=", "<="};
constexpr std::array<std::string_view, 9> kEffectSymbols = {"=", "+", "-", "*", "/", "%", "**", "//", "not"};

template <std::size_t N>
int32_t find_symbol(const std::array<std::string_view, N>& symbols, std::string_view symbol) {
    for (std::size_t i = 0; i < N; ++i) {
        if (symbols[i] == symbol) {
            return static_cast<int32_t>(i);
        }
    }
    return -1;
}

}  // namespace

bool is_condition_op(int32_t op) { return op >= 0 && static_cast<std::size_t>(op) < kConditionSymbols.size(); }

bool is_effect_op(int32_t op) { return op >= 0 && static_cast<std::size_t>(op) < kEffectSymbols.size(); }

std::string_view to_symbol(ConditionOp op) {
    const auto index = static_cast<int32_t>(op);
    return is_condition_op(index) ? kConditionSymbols[static_cast<std::size_t>(index)] : std::string_view();
}

std::string_view to_symbol(EffectOp op) {
    const auto index = static_cast<int32_t>(op);
    return is_effect_op(index) ? kEffectSymbols[static_cast<std::size_t>(index)] : std::string_view();
}

bool try_parse_condition(std::string_view symbol, ConditionOp& out) {
    const int32_t index = find_symbol(kConditionSymbols, symbol);
    out = index >= 0 ? static_cast<ConditionOp>(index) : ConditionOp::Equal;
    return index >= 0;
}

bool try_parse_effect(std::string_view symbol, EffectOp& out) {
    const int32_t index = find_symbol(kEffectSymbols, symbol);
    out = index >= 0 ? static_cast<EffectOp>(index) : EffectOp::Set;
    return index >= 0;
}

}  // namespace htn
