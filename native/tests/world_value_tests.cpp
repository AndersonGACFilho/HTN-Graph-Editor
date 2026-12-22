// Port of HtnGraph.Tests.World.WorldValueTests (#7). Not ported, as #60 lists: FromString_Null,
// the implicit conversions and AsInt_OnFloat (C#-only API).
#include <clocale>
#include <cmath>
#include <limits>
#include <string>

#include "htn/text.hpp"
#include "htn/value.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::Value;
using htn::ValueKind;
using htn_test::f;
using htn_test::i;

namespace {

std::string float_text(double value) {
    std::string text;
    htn::append_float(text, value);
    return text;
}

}  // namespace

HTN_TEST(Default_NewStruct_IsBoolFalse) {
    const Value value;
    HTN_CHECK(value.kind() == ValueKind::Bool && !value.as_bool());
}

HTN_TEST(IsNumber_Bool_IsFalse) { HTN_CHECK(!Value::from_bool(true).is_number()); }

HTN_TEST(ToDouble_OnInt_ReturnsDouble) { HTN_CHECK(i(3).to_double() == 3.0); }

HTN_TEST(Equals_IntAndFloatSameNumber_IsFalse) { HTN_CHECK(!i(1).strict_equals(f(1.0))); }

HTN_TEST(Equals_NaNAndNaN_IsTrue) {
    const double nan = std::numeric_limits<double>::quiet_NaN();
    HTN_CHECK(f(nan).strict_equals(f(nan)));
}

HTN_TEST(GetHashCode_PositiveAndNegativeZero_AreEqual) { HTN_CHECK(f(0.0).hash() == f(-0.0).hash()); }

HTN_TEST(ToString_IntegralFloat_AppendsPointZero) { HTN_CHECK(float_text(2.0) == "2.0"); }

HTN_TEST(ToString_UnderPortugueseCulture_UsesDot) {
    // The C locale of the process (when pt_BR is installed) must not change the decimal point.
    const char* applied = std::setlocale(LC_ALL, "pt_BR.UTF-8");
    const std::string text = float_text(0.5);
    if (applied != nullptr) {
        std::setlocale(LC_ALL, "C");
    }
    HTN_CHECK(text == "0.5");
}

HTN_TEST(ToString_PositiveInfinity_IsInfinity) {
    HTN_CHECK(float_text(std::numeric_limits<double>::infinity()) == "Infinity");
}
