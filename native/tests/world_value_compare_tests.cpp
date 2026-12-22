// Port of HtnGraph.Tests.World.WorldValueCompareTests (#7), every case: an exception type reads
// as the status the core returns (WorldValueException is Type, ArgumentOutOfRangeException is
// Argument), and Compare_Numbers_DoesNotAllocate counts operator new.
#include <limits>
#include <string>

#include "allocation_counter.hpp"
#include "htn/value.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::ConditionOp;
using htn::Status;
using htn::Value;
using htn_test::b;
using htn_test::compare;
using htn_test::f;
using htn_test::i;

namespace {

constexpr double kNaN = std::numeric_limits<double>::quiet_NaN();
constexpr double kInfinity = std::numeric_limits<double>::infinity();

bool holds(const htn_test::Compared& c) { return c.status == Status::Ok && c.result; }

bool fails(const htn_test::Compared& c) { return c.status == Status::Ok && !c.result; }

}  // namespace

HTN_TEST(Equal_SameBools_IsTrue) { HTN_CHECK(holds(compare(b(true), ConditionOp::Equal, b(true)))); }

HTN_TEST(Equal_BoolAndOne_IsFalse) { HTN_CHECK(fails(compare(b(true), ConditionOp::Equal, i(1)))); }

HTN_TEST(Equal_IntAndEqualFloat_IsTrue) { HTN_CHECK(holds(compare(i(1), ConditionOp::Equal, f(1.0)))); }

HTN_TEST(Equal_LargeIntAndNearestFloat_IsFalse) {
    HTN_CHECK(fails(compare(i(9007199254740993), ConditionOp::Equal, f(9007199254740992.0))));
}

HTN_TEST(Equal_StringAndInt_IsFalse) {
    htn::Symbols symbols = htn_test::symbols_with({}, {"1"});
    HTN_CHECK(fails(compare(Value::from_string(symbols.strings.find("1")), ConditionOp::Equal, i(1))));
}

HTN_TEST(Equal_SameStrings_IsTrue) {
    htn::Symbols symbols = htn_test::symbols_with({}, {"abc"});
    const Value first = Value::from_string(symbols.strings.find("abc"));
    const Value second = Value::from_string(symbols.strings.find("abc"));
    HTN_CHECK(holds(compare(first, ConditionOp::Equal, second)));
}

HTN_TEST(Equal_NaNAndNaN_IsFalse) { HTN_CHECK(fails(compare(f(kNaN), ConditionOp::Equal, f(kNaN)))); }

HTN_TEST(NotEqual_NaNAndNaN_IsTrue) { HTN_CHECK(holds(compare(f(kNaN), ConditionOp::NotEqual, f(kNaN)))); }

HTN_TEST(Greater_IntAndSmallerFloat_IsTrue) { HTN_CHECK(holds(compare(i(2), ConditionOp::Greater, f(1.5)))); }

HTN_TEST(Less_IntAndPositiveInfinity_IsTrue) { HTN_CHECK(holds(compare(i(5), ConditionOp::Less, f(kInfinity)))); }

HTN_TEST(Greater_IntAndNegativeInfinity_IsTrue) {
    HTN_CHECK(holds(compare(i(5), ConditionOp::Greater, f(-kInfinity))));
}

HTN_TEST(GreaterOrEqual_IntAndEqualFloat_IsTrue) {
    HTN_CHECK(holds(compare(i(3), ConditionOp::GreaterOrEqual, f(3.0))));
}

HTN_TEST(LessOrEqual_FloatAndNaN_IsFalse) { HTN_CHECK(fails(compare(f(1.0), ConditionOp::LessOrEqual, f(kNaN)))); }

HTN_TEST(Greater_BoolOperand_ThrowsWorldValueException) {
    HTN_CHECK(compare(b(true), ConditionOp::Greater, i(1)).status == Status::Type);
}

HTN_TEST(Less_StringOperand_ThrowsWorldValueException) {
    HTN_CHECK(compare(Value::from_string(0), ConditionOp::Less, i(1)).status == Status::Type);
}

HTN_TEST(Greater_BoolOperand_MessageNamesOperatorAndKinds) {
    HTN_CHECK(compare(b(true), ConditionOp::Greater, i(1)).error.message
              == "Operator '>' requires numeric values. Got Bool and Int.");
}

HTN_TEST(Compare_UndefinedOperator_ThrowsArgumentOutOfRangeException) {
    HTN_CHECK(compare(i(1), static_cast<ConditionOp>(99), i(1)).status == Status::Argument);
}

HTN_TEST(Compare_Numbers_DoesNotAllocate) {
    const Value integer = i(7);
    const Value real = f(2.5);
    htn::ErrorInfo error;
    bool result = false;
    const int64_t before = htn_test::allocation_count();
    for (int32_t op = 0; op <= static_cast<int32_t>(ConditionOp::LessOrEqual); ++op) {
        htn::compare_values(integer, static_cast<ConditionOp>(op), real, result, error);
        htn::compare_values(real, static_cast<ConditionOp>(op), integer, result, error);
        htn::compare_values(integer, static_cast<ConditionOp>(op), integer, result, error);
        htn::compare_values(real, static_cast<ConditionOp>(op), real, result, error);
    }
    HTN_CHECK(htn_test::allocation_count() == before);
}

// The example of rule 8 orders exactly: converting the Int to double would call them equal.
HTN_TEST(Greater_LargeIntAndNearestFloat_IsTrue) {
    HTN_CHECK(holds(compare(i(9007199254740993), ConditionOp::Greater, f(9007199254740992.0))));
}
