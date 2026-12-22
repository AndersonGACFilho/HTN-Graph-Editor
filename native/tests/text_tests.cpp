// Text of Floats and ordinal order, checked against what the C# core prints on Unity's runtime
// (expected texts taken from double.ToString("R", InvariantCulture) on Unity 6000.6.2f1's Mono
// class libraries, plus the ".0" of rule 22).
#include <cmath>
#include <cstdio>
#include <limits>
#include <string>

#include "htn/text.hpp"
#include "test_framework.hpp"

namespace {

std::string text(double value) {
    std::string out;
    htn::append_float(out, value);
    return out;
}

struct Case {
    double value;
    const char* expected;
};

}  // namespace

HTN_TEST(FormatFloat_MonoRoundtripTable_MatchesTheCSharpText) {
    const Case cases[] = {
        {2.0, "2.0"},
        {0.5, "0.5"},
        {0.1 + 0.2, "0.30000000000000004"},
        {1.0 / 3.0, "0.33333333333333331"},
        {1e14, "100000000000000.0"},
        {1e15, "1E+15"},
        {1e16, "1E+16"},
        {123456789012345.0, "123456789012345.0"},
        {1234567890123456.0, "1234567890123456.0"},
        {12345678901234567.0, "12345678901234568.0"},
        {1e-4, "0.0001"},
        {1e-5, "1E-05"},
        {0.0001234, "0.0001234"},
        {2.5e-7, "2.5E-07"},
        {5e-324, "4.94065645841247E-324"},
        {1e308, "1E+308"},
        {1.7976931348623157e308, "1.7976931348623157E+308"},
        {1.5e300, "1.5E+300"},
        {1e21, "1E+21"},
        {9007199254740993.0, "9007199254740992.0"},
        {123456789.123456789, "123456789.12345679"},
        {-8.0, "-8.0"},
        {400.0, "400.0"},
        {-0.297611236572265625, "-0.29761123657226563"},
        {-0.0, "0.0"},
        {std::numeric_limits<double>::quiet_NaN(), "NaN"},
        {-std::numeric_limits<double>::infinity(), "-Infinity"},
    };
    bool all = true;
    for (const Case& c : cases) {
        const std::string actual = text(c.value);
        if (actual != c.expected) {
            std::printf("  %s expected, got %s\n", c.expected, actual.c_str());
            all = false;
        }
    }
    HTN_CHECK(all);
}

HTN_TEST(AppendInt_Extremes_PrintsDecimalDigits) {
    std::string out;
    htn::append_int(out, std::numeric_limits<int64_t>::min());
    HTN_CHECK(out == "-9223372036854775808");
}

HTN_TEST(OrdinalLess_UppercaseAndLowercase_UppercaseFirst) {
    HTN_CHECK(htn::ordinal_less("B", "a") && !htn::ordinal_less("a", "B"));
}

HTN_TEST(OrdinalLess_Prefix_ShorterFirst) {
    HTN_CHECK(htn::ordinal_less("ab", "abc") && !htn::ordinal_less("abc", "ab"));
}

HTN_TEST(OrdinalLess_SupplementaryAgainstHighBmp_FollowsUtf16) {
    // U+1F600 against U+FF21: UTF-16 puts the surrogate pair first; byte order would not.
    HTN_CHECK(htn::ordinal_less("\xF0\x9F\x98\x80", "\xEF\xBC\xA1")
              && !htn::ordinal_less("\xEF\xBC\xA1", "\xF0\x9F\x98\x80"));
}

HTN_TEST(OrdinalLess_SupplementaryAgainstLowBmp_FollowsUtf16) {
    // U+00E9 (lower than the surrogates) sorts before U+1F600.
    HTN_CHECK(htn::ordinal_less("\xC3\xA9", "\xF0\x9F\x98\x80"));
}
