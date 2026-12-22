// Helpers shared by the world value and world state tests.
#pragma once

#include <cstdint>
#include <initializer_list>
#include <string_view>

#include "htn/status.hpp"
#include "htn/string_pool.hpp"
#include "htn/value.hpp"
#include "htn/world_state.hpp"

namespace htn_test {

/** Symbols with `keys` interned in order (key ids 0, 1, ...) and the String literals `strings`. */
inline htn::Symbols symbols_with(std::initializer_list<std::string_view> keys,
                                 std::initializer_list<std::string_view> strings = {}) {
    htn::Symbols symbols;
    int32_t id = -1;
    for (const std::string_view key : keys) {
        symbols.keys.intern(key, id);
    }
    for (const std::string_view text : strings) {
        symbols.strings.intern(text, id);
    }
    return symbols;
}

inline htn::Value b(bool value) { return htn::Value::from_bool(value); }
inline htn::Value i(int64_t value) { return htn::Value::from_int(value); }
inline htn::Value f(double value) { return htn::Value::from_float(value); }

/** Outcome of compare_values. */
struct Compared {
    htn::Status status = htn::Status::Ok;
    bool result = false;
    htn::ErrorInfo error;
};

inline Compared compare(const htn::Value& current, htn::ConditionOp op, const htn::Value& expected) {
    Compared c;
    c.status = htn::compare_values(current, op, expected, c.result, c.error);
    return c;
}

/** Outcome of apply_operator. */
struct Applied {
    htn::Status status = htn::Status::Ok;
    htn::Value value;
    htn::ErrorInfo error;
};

inline Applied apply(const htn::Value& current, htn::EffectOp op, const htn::Value& operand) {
    Applied a;
    a.status = htn::apply_operator(current, op, operand, a.value, a.error);
    return a;
}

/** True when `a` succeeded with a value strictly equal to `expected`. */
inline bool yields(const Applied& a, const htn::Value& expected) {
    return a.status == htn::Status::Ok && a.value.strict_equals(expected);
}

}  // namespace htn_test
