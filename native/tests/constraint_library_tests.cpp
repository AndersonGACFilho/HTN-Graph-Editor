// Port of HtnGraph.Tests.Conditions.ConstraintLibraryTests (#9). The native library is filled one
// constraint at a time; a rejected constraint leaves it unchanged.
#include <string>

#include "htn/constraints.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::Constraint;
using htn::ConstraintId;
using htn::ConstraintLibrary;
using htn::Status;
using htn_test::i;
using htn_test::named;

namespace {

// Keys a (0), b (1).
const htn::Symbols& symbols() {
    static const htn::Symbols value = htn_test::symbols_with({"a", "b"});
    return value;
}

htn::ConditionListBuilder builder() { return htn::ConditionListBuilder(symbols()); }

Constraint ready(htn::KeyId key) { return named("Ready", builder().is(key, i(1))); }

}  // namespace

HTN_TEST(Constructor_DuplicateName_ThrowsArgumentException) {
    ConstraintLibrary library;
    ConstraintId id = -1;
    htn::ErrorInfo error;
    library.add(ready(0), id, error);
    const Status status = library.add(ready(1), id, error);
    HTN_CHECK(status == Status::Argument && error.argument == htn::ArgumentKind::Library
              && error.group_kind == htn::GroupKind::Constraint && error.message == "Duplicate constraint name 'Ready'"
              && library.size() == 1);
}

HTN_TEST(Constructor_EqualDuplicate_ThrowsArgumentException) {
    const Constraint constraint = ready(0);
    ConstraintLibrary library;
    ConstraintId id = -1;
    htn::ErrorInfo error;
    library.add(constraint, id, error);
    HTN_CHECK(library.add(constraint, id, error) == Status::Argument);
}

HTN_TEST(TryGet_KnownName_ReturnsConstraint) {
    const ConstraintLibrary library = htn_test::library_of(ready(0));
    const ConstraintId found = library.find("Ready");
    HTN_CHECK(found == 0 && library.at(found).equals(ready(0)));
}

HTN_TEST(TryGet_NameDifferingInCase_ReturnsFalse) { HTN_CHECK(htn_test::library_of(ready(0)).find("ready") == -1); }

HTN_TEST(Get_UnknownName_ThrowsKeyNotFoundException) {
    const ConstraintLibrary empty;
    ConstraintId id = -1;
    htn::ErrorInfo error;
    const Status status = empty.get("Ready", id, error);
    HTN_CHECK(status == Status::NotFound && error.message == "No constraint named 'Ready'");
}

HTN_TEST(Constraints_AfterConstruction_KeepGivenOrder) {
    const ConstraintLibrary library =
        htn_test::library_of(named("Zeta", builder().is(0, i(1))), named("Alpha", builder().is(1, i(1))));
    HTN_CHECK(library.at(0).name() == "Zeta" && library.at(1).name() == "Alpha");
}

HTN_TEST(Empty_Count_IsZero) { HTN_CHECK(ConstraintLibrary().size() == 0); }

HTN_TEST(Get_KnownName_ReturnsItsId) {
    const ConstraintLibrary library =
        htn_test::library_of(named("Zeta", builder().is(0, i(1))), named("Alpha", builder().is(1, i(1))));
    ConstraintId id = -1;
    htn::ErrorInfo error;
    HTN_CHECK(library.get("Alpha", id, error) == Status::Ok && id == 1);
}
