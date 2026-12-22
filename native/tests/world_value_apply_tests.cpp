// Port of HtnGraph.Tests.World.WorldValueApplyTests (#7), every case: an exception type reads as
// the status the core returns (WorldValueException is Type, DivideByZeroException DivideByZero,
// OverflowException Overflow, ArgumentOutOfRangeException Argument), and
// Apply_Numbers_DoesNotAllocate counts operator new.
#include <cmath>
#include <limits>

#include "allocation_counter.hpp"
#include "htn/value.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::EffectOp;
using htn::Status;
using htn::Value;
using htn::ValueKind;
using htn_test::apply;
using htn_test::b;
using htn_test::f;
using htn_test::i;
using htn_test::yields;

namespace {

constexpr int64_t kMaxInt = std::numeric_limits<int64_t>::max();
constexpr int64_t kMinInt = std::numeric_limits<int64_t>::min();
constexpr double kNaN = std::numeric_limits<double>::quiet_NaN();
constexpr double kInfinity = std::numeric_limits<double>::infinity();

}  // namespace

HTN_TEST(Set_AnyCurrent_ReturnsOperand) {
    htn::Symbols symbols = htn_test::symbols_with({}, {"text"});
    const Value text = Value::from_string(symbols.strings.find("text"));
    HTN_CHECK(yields(apply(i(5), EffectOp::Set, text), text));
}

HTN_TEST(Not_True_ReturnsFalse) { HTN_CHECK(yields(apply(b(true), EffectOp::Not, b(false)), b(false))); }

HTN_TEST(Not_IntCurrent_ThrowsWorldValueException) {
    HTN_CHECK(apply(i(1), EffectOp::Not, b(false)).status == Status::Type);
}

HTN_TEST(Add_TwoInts_ReturnsInt) { HTN_CHECK(yields(apply(i(2), EffectOp::Add, i(3)), i(5))); }

HTN_TEST(Add_IntAndFloat_ReturnsFloat) { HTN_CHECK(yields(apply(i(2), EffectOp::Add, f(0.5)), f(2.5))); }

HTN_TEST(Add_IntOverflow_ThrowsOverflowException) {
    HTN_CHECK(apply(i(kMaxInt), EffectOp::Add, i(1)).status == Status::Overflow);
}

HTN_TEST(Add_BoolOperand_ThrowsWorldValueException) {
    HTN_CHECK(apply(i(1), EffectOp::Add, b(true)).status == Status::Type);
}

HTN_TEST(Add_StringOperand_ThrowsWorldValueException) {
    HTN_CHECK(apply(i(1), EffectOp::Add, Value::from_string(0)).status == Status::Type);
}

HTN_TEST(Multiply_LargeFloats_ReturnsPositiveInfinity) {
    HTN_CHECK(yields(apply(f(1e308), EffectOp::Multiply, f(10.0)), f(kInfinity)));
}

HTN_TEST(Divide_TwoInts_ReturnsFloat) { HTN_CHECK(yields(apply(i(7), EffectOp::Divide, i(2)), f(3.5))); }

HTN_TEST(Divide_EvenInts_ReturnsFloatKind) {
    HTN_CHECK(apply(i(4), EffectOp::Divide, i(2)).value.kind() == ValueKind::Float);
}

HTN_TEST(Divide_ByIntZero_ThrowsDivideByZeroException) {
    HTN_CHECK(apply(i(1), EffectOp::Divide, i(0)).status == Status::DivideByZero);
}

HTN_TEST(Divide_ByNegativeFloatZero_ThrowsDivideByZeroException) {
    HTN_CHECK(apply(f(1.0), EffectOp::Divide, f(-0.0)).status == Status::DivideByZero);
}

HTN_TEST(Divide_BoolByZero_ThrowsWorldValueException) {
    HTN_CHECK(apply(b(true), EffectOp::Divide, i(0)).status == Status::Type);
}

HTN_TEST(Modulo_NegativeIntDividend_TakesDivisorSign) { HTN_CHECK(yields(apply(i(-7), EffectOp::Modulo, i(3)), i(2))); }

HTN_TEST(Modulo_NegativeIntDivisor_TakesDivisorSign) { HTN_CHECK(yields(apply(i(7), EffectOp::Modulo, i(-3)), i(-2))); }

HTN_TEST(Modulo_MinValueByMinusOne_ReturnsZero) { HTN_CHECK(yields(apply(i(kMinInt), EffectOp::Modulo, i(-1)), i(0))); }

HTN_TEST(Modulo_NegativeFloatDividend_TakesDivisorSign) {
    HTN_CHECK(yields(apply(f(-7.5), EffectOp::Modulo, i(2)), f(0.5)));
}

HTN_TEST(Modulo_NegativeFloatDivisor_TakesDivisorSign) {
    HTN_CHECK(yields(apply(f(7.5), EffectOp::Modulo, i(-2)), f(-0.5)));
}

HTN_TEST(Modulo_ZeroByNegativeFloat_ReturnsNegativeZero) {
    const double result = apply(f(0.0), EffectOp::Modulo, f(-2.0)).value.as_float();
    HTN_CHECK(std::isinf(1.0 / result) && 1.0 / result < 0.0);
}

HTN_TEST(Modulo_ByZero_ThrowsDivideByZeroException) {
    HTN_CHECK(apply(i(5), EffectOp::Modulo, i(0)).status == Status::DivideByZero);
}

HTN_TEST(FloorDivide_PositiveInts_Truncates) { HTN_CHECK(yields(apply(i(7), EffectOp::FloorDivide, i(2)), i(3))); }

HTN_TEST(FloorDivide_NegativeIntDividend_RoundsDown) {
    HTN_CHECK(yields(apply(i(-7), EffectOp::FloorDivide, i(2)), i(-4)));
}

HTN_TEST(FloorDivide_NegativeIntDivisor_RoundsDown) {
    HTN_CHECK(yields(apply(i(7), EffectOp::FloorDivide, i(-2)), i(-4)));
}

HTN_TEST(FloorDivide_MinValueByMinusOne_ThrowsOverflowException) {
    HTN_CHECK(apply(i(kMinInt), EffectOp::FloorDivide, i(-1)).status == Status::Overflow);
}

HTN_TEST(FloorDivide_Floats_ReturnsFloorAsFloat) {
    HTN_CHECK(yields(apply(f(7.5), EffectOp::FloorDivide, i(2)), f(3.0)));
}

HTN_TEST(FloorDivide_NegativeFloat_RoundsDown) {
    HTN_CHECK(yields(apply(f(-7.5), EffectOp::FloorDivide, i(2)), f(-4.0)));
}

HTN_TEST(FloorDivide_IntByFloat_ReturnsFloatKind) {
    HTN_CHECK(yields(apply(i(7), EffectOp::FloorDivide, f(2.0)), f(3.0)));
}

HTN_TEST(FloorDivide_ByZero_ThrowsDivideByZeroException) {
    HTN_CHECK(apply(f(5.0), EffectOp::FloorDivide, f(0.0)).status == Status::DivideByZero);
}

HTN_TEST(Power_IntsNonNegativeExponent_ReturnsInt) { HTN_CHECK(yields(apply(i(2), EffectOp::Power, i(10)), i(1024))); }

HTN_TEST(Power_ZeroToZero_ReturnsOne) { HTN_CHECK(yields(apply(i(0), EffectOp::Power, i(0)), i(1))); }

HTN_TEST(Power_IntNegativeExponent_ReturnsFloat) { HTN_CHECK(yields(apply(i(2), EffectOp::Power, i(-1)), f(0.5))); }

HTN_TEST(Power_ZeroToNegativeExponent_ThrowsDivideByZeroException) {
    HTN_CHECK(apply(i(0), EffectOp::Power, i(-1)).status == Status::DivideByZero);
}

HTN_TEST(Power_IntOverflow_ThrowsOverflowException) {
    HTN_CHECK(apply(i(2), EffectOp::Power, i(63)).status == Status::Overflow);
}

HTN_TEST(Power_NaNToZero_ReturnsOne) { HTN_CHECK(yields(apply(f(kNaN), EffectOp::Power, i(0)), f(1.0))); }

HTN_TEST(Power_OneToNaN_ReturnsOne) { HTN_CHECK(yields(apply(f(1.0), EffectOp::Power, f(kNaN)), f(1.0))); }

HTN_TEST(Power_MinusOneToInfinity_ReturnsOne) {
    HTN_CHECK(yields(apply(f(-1.0), EffectOp::Power, f(kInfinity)), f(1.0)));
}

HTN_TEST(Power_NegativeBaseFractionalExponent_ThrowsWorldValueException) {
    HTN_CHECK(apply(f(-8.0), EffectOp::Power, f(0.5)).status == Status::Type);
}

HTN_TEST(Power_FloatOverflow_ThrowsOverflowException) {
    HTN_CHECK(apply(f(10.0), EffectOp::Power, i(400)).status == Status::Overflow);
}

HTN_TEST(Apply_UndefinedOperator_ThrowsArgumentOutOfRangeException) {
    HTN_CHECK(apply(i(1), static_cast<EffectOp>(99), i(1)).status == Status::Argument);
}

HTN_TEST(Apply_Numbers_DoesNotAllocate) {
    const Value integer = i(7);
    const Value real = f(2.5);
    htn::ErrorInfo error;
    Value out;
    const int64_t before = htn_test::allocation_count();
    htn::apply_operator(integer, EffectOp::Set, real, out, error);
    htn::apply_operator(b(true), EffectOp::Not, integer, out, error);
    htn::apply_operator(integer, EffectOp::Add, integer, out, error);
    htn::apply_operator(integer, EffectOp::Subtract, real, out, error);
    htn::apply_operator(integer, EffectOp::Multiply, integer, out, error);
    htn::apply_operator(integer, EffectOp::Divide, real, out, error);
    htn::apply_operator(integer, EffectOp::Modulo, integer, out, error);
    htn::apply_operator(real, EffectOp::Modulo, real, out, error);
    htn::apply_operator(integer, EffectOp::FloorDivide, integer, out, error);
    htn::apply_operator(real, EffectOp::FloorDivide, real, out, error);
    htn::apply_operator(integer, EffectOp::Power, integer, out, error);
    htn::apply_operator(real, EffectOp::Power, real, out, error);
    HTN_CHECK(htn_test::allocation_count() == before);
}

// Messages, worded as the C# core words them.
HTN_TEST(Add_IntOverflow_MessageShowsTheOperands) {
    HTN_CHECK(apply(i(kMaxInt), EffectOp::Add, i(1)).error.message
              == "Operator '+' overflows a 64-bit integer: 9223372036854775807 + 1.");
}

HTN_TEST(FloorDivide_MinValueByMinusOne_MessageShowsTheOperands) {
    HTN_CHECK(apply(i(kMinInt), EffectOp::FloorDivide, i(-1)).error.message
              == "Operator '//' overflows a 64-bit integer: -9223372036854775808 // -1.");
}

HTN_TEST(Power_IntOverflow_MessageShowsBaseAndExponent) {
    HTN_CHECK(apply(i(2), EffectOp::Power, i(63)).error.message
              == "Operator '**' overflows a 64-bit integer: 2 ** 63.");
}

HTN_TEST(Power_FloatOverflow_MessageShowsBothFloats) {
    HTN_CHECK(apply(f(10.0), EffectOp::Power, i(400)).error.message
              == "Operator '**' overflows a double: 10.0 ** 400.0.");
}

HTN_TEST(Power_NegativeBaseFractionalExponent_MessageShowsBothFloats) {
    HTN_CHECK(apply(f(-8.0), EffectOp::Power, f(0.5)).error.message
              == "Operator '**' has no real result for base -8.0 and exponent 0.5.");
}

HTN_TEST(Not_IntCurrent_MessageNamesTheKind) {
    HTN_CHECK(apply(i(1), EffectOp::Not, b(false)).error.message == "Operator 'not' requires a Bool value. Got Int.");
}

HTN_TEST(Add_StringOperand_MessageNamesTheKinds) {
    HTN_CHECK(apply(i(1), EffectOp::Add, Value::from_string(0)).error.message
              == "Operator '+' requires numeric values. Got Int and String.");
}

HTN_TEST(DivideByZero_EachOperator_UsesItsMessage) {
    HTN_CHECK(apply(i(1), EffectOp::Divide, i(0)).error.message == "Cannot divide by zero"
              && apply(i(1), EffectOp::Modulo, i(0)).error.message == "Cannot modulo by zero"
              && apply(i(1), EffectOp::FloorDivide, i(0)).error.message == "Cannot floor-divide by zero"
              && apply(i(0), EffectOp::Power, i(-1)).error.message == "Cannot raise zero to a negative power");
}
