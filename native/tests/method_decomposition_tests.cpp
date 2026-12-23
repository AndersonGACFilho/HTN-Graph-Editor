// #16: every test of the C# MethodDecompositionTests on the core's self-contained record (methods are
// indices: First is 0, Second is 1 of compound 0).
#include <vector>

#include "htn/planner.hpp"
#include "test_framework.hpp"

namespace {

constexpr int32_t kTask = 0;
constexpr int32_t kFirst = 0;
constexpr int32_t kSecond = 1;

htn::MethodDecomposition record(int32_t failed_count) {
    htn::MethodDecomposition out;
    htn::ErrorInfo error;
    htn::MethodDecomposition::make(kSecond, kTask, 3, 5, 1, {kFirst, kSecond}, failed_count, false, out, error);
    return out;
}

}  // namespace

HTN_TEST(Rebased_NewSpan_KeepsMethodAndCandidates) {
    htn::MethodDecomposition expected;
    htn::MethodDecomposition rebased;
    htn::ErrorInfo error;
    htn::MethodDecomposition::make(kSecond, kTask, 0, 2, 1, {kFirst, kSecond}, 1, true, expected, error);
    HTN_CHECK(record(1).rebased(0, 2, true, rebased, error) == htn::Status::Ok && rebased == expected);
}

HTN_TEST(Equals_SameFields_ReturnsTrue) { HTN_CHECK(record(1) == record(1)); }

HTN_TEST(Equals_DifferentFailedList_ReturnsFalse) { HTN_CHECK(!(record(1) == record(0))); }

HTN_TEST(Constructor_EndBeforeStart_ThrowsArgumentOutOfRangeException) {
    htn::MethodDecomposition out;
    htn::ErrorInfo error;
    HTN_CHECK(htn::MethodDecomposition::make(kSecond, kTask, 3, 2, 0, {kSecond}, 0, false, out, error)
                  == htn::Status::Argument
              && error.argument == htn::ArgumentKind::EndIndex && error.a == 2
              && error.message == "The end index must not be below the start index.");
}

HTN_TEST(IsEmpty_StartEqualsEnd_ReturnsTrue) {
    htn::MethodDecomposition out;
    htn::ErrorInfo error;
    htn::MethodDecomposition::make(kSecond, kTask, 2, 2, 0, {kSecond}, 0, false, out, error);
    HTN_CHECK(out.is_empty());
}

HTN_TEST(Constructor_NegativeStart_ThrowsArgumentOutOfRangeException) {
    htn::MethodDecomposition out;
    htn::ErrorInfo error;
    HTN_CHECK(htn::MethodDecomposition::make(kSecond, kTask, -1, 2, 0, {kSecond}, 0, false, out, error)
                  == htn::Status::Argument
              && error.argument == htn::ArgumentKind::StartIndex
              && error.message == "The start index must not be negative.");
}

HTN_TEST(Constructor_NegativeDepth_ThrowsArgumentOutOfRangeException) {
    htn::MethodDecomposition out;
    htn::ErrorInfo error;
    HTN_CHECK(htn::MethodDecomposition::make(kSecond, kTask, 0, 0, -1, {kSecond}, 0, false, out, error)
                  == htn::Status::Argument
              && error.argument == htn::ArgumentKind::Depth && error.message == "The depth must not be negative.");
}

HTN_TEST(Constructor_FailedCountAboveCandidates_IsArgument) {
    htn::MethodDecomposition out;
    htn::ErrorInfo error;
    HTN_CHECK(htn::MethodDecomposition::make(kSecond, kTask, 0, 0, 0, {kSecond}, 2, false, out, error)
                  == htn::Status::Argument
              && error.argument == htn::ArgumentKind::Failed
              && error.message == "The failed count must lie in [0, 1], got 2.");
}

HTN_TEST(Failed_IsThePrefixOfTheCandidates) {
    HTN_CHECK(record(1).failed().size() == 1 && record(1).failed()[0] == kFirst && record(1).candidates().size() == 2);
}
