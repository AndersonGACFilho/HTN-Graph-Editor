// Port of HtnGraph.Tests.Conditions.UnsatisfiedConditionFreeLogicTests (#59). The native entry is
// a plain record (htn::Unsatisfied, condition -1 for free logic). Not ported:
// Constructor_NullConditionForDataConstraint (C#-only constructor check).
#include <memory>
#include <string>

#include "htn/constraints.hpp"
#include "htn/world_state.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::Unsatisfied;

namespace {

const htn::Symbols& symbols() {
    static const htn::Symbols value = htn_test::symbols_with({"x"});
    return value;
}

Unsatisfied opaque_entry() { return Unsatisfied{0, -1, false, htn::Value()}; }

}  // namespace

HTN_TEST(Constructor_NullConditionForOpaqueConstraint_IsAllowed) { HTN_CHECK(opaque_entry().is_opaque()); }

HTN_TEST(IsKeyMissing_OpaqueEntry_IsFalse) { HTN_CHECK(!opaque_entry().is_key_missing()); }

HTN_TEST(ToString_OpaqueEntry_NamesConstraintAndOrigin) {
    const htn::Constraint constraint =
        htn_test::custom("Has A or B", std::make_shared<htn_test::FixedCheck>(0), "/x/Domain.cs", 42);
    std::string text;
    htn::append_text(text, opaque_entry(), constraint, htn::WorldState(symbols()));
    HTN_CHECK(text == "Has A or B: free logic not satisfied (lambda at Domain.cs:42)");
}
