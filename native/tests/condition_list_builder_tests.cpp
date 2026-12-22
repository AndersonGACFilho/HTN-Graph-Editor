// Port of HtnGraph.Tests.Conditions.ConditionListBuilderTests (#9). Not ported: AddCondition_Null
// (C#-only API). The last cases cover the native builder's first-failure rule.
#include <vector>

#include "htn/conditions.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::ConditionListBuilder;
using htn::ConditionOp;
using htn::Status;
using htn_test::b;
using htn_test::i;

namespace {

// Keys a (0), b (1).
const htn::Symbols& symbols() {
    static const htn::Symbols value = htn_test::symbols_with({"a", "b"});
    return value;
}

constexpr htn::KeyId kA = 0;
constexpr htn::KeyId kB = 1;

// The operator of the only condition the builder holds, or -1.
int32_t single_operator(const ConditionListBuilder& builder) {
    return builder.conditions().size() == 1 ? static_cast<int32_t>(builder.conditions()[0].op) : -1;
}

}  // namespace

HTN_TEST(Is_Called_AddsEqualCondition) {
    HTN_CHECK(single_operator(ConditionListBuilder(symbols()).is(kA, i(1)))
              == static_cast<int32_t>(ConditionOp::Equal));
}

HTN_TEST(IsNot_Called_AddsNotEqualCondition) {
    HTN_CHECK(single_operator(ConditionListBuilder(symbols()).is_not(kA, i(1)))
              == static_cast<int32_t>(ConditionOp::NotEqual));
}

HTN_TEST(Greater_Called_AddsGreaterCondition) {
    HTN_CHECK(single_operator(ConditionListBuilder(symbols()).greater(kA, i(1)))
              == static_cast<int32_t>(ConditionOp::Greater));
}

HTN_TEST(Less_Called_AddsLessCondition) {
    HTN_CHECK(single_operator(ConditionListBuilder(symbols()).less(kA, i(1)))
              == static_cast<int32_t>(ConditionOp::Less));
}

HTN_TEST(GreaterOrEqual_Called_AddsGreaterOrEqualCondition) {
    HTN_CHECK(single_operator(ConditionListBuilder(symbols()).greater_or_equal(kA, i(1)))
              == static_cast<int32_t>(ConditionOp::GreaterOrEqual));
}

HTN_TEST(LessOrEqual_Called_AddsLessOrEqualCondition) {
    HTN_CHECK(single_operator(ConditionListBuilder(symbols()).less_or_equal(kA, i(1)))
              == static_cast<int32_t>(ConditionOp::LessOrEqual));
}

HTN_TEST(Greater_BoolValue_ThrowsWorldValueException) {
    ConditionListBuilder builder(symbols());
    builder.greater(kA, b(true));
    HTN_CHECK(builder.status() == Status::Type);
}

HTN_TEST(ToList_LaterAddition_DoesNotChangeSnapshot) {
    ConditionListBuilder builder(symbols());
    builder.is(kA, i(1));
    const std::vector<htn::Condition> snapshot = builder.to_list();
    builder.is(kB, i(2));
    HTN_CHECK(snapshot.size() == 1);
}

HTN_TEST(Append_AfterAFailure_IsIgnored) {
    ConditionListBuilder builder(symbols());
    builder.is(kA, i(1)).greater(kA, b(true)).is(kB, i(2));
    HTN_CHECK(builder.conditions().size() == 1);
}

HTN_TEST(Append_TwoFailures_KeepsTheFirst) {
    ConditionListBuilder builder(symbols());
    builder.append(kA, 42, i(1)).greater(kB, b(true));
    HTN_CHECK(builder.status() == Status::Argument && builder.error().argument == htn::ArgumentKind::Operator);
}

HTN_TEST(AddCondition_ExistingCondition_AddsIt) {
    ConditionListBuilder source(symbols());
    source.less(kB, i(3));
    ConditionListBuilder builder(symbols());
    builder.add_condition(source.conditions()[0]);
    HTN_CHECK(builder.conditions().size() == 1 && htn::equals(builder.conditions()[0], source.conditions()[0]));
}
