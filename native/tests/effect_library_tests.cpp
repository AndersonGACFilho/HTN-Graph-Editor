// Port of HtnGraph.Tests.Effects.EffectLibraryTests (#10).
#include <cstdint>

#include "htn/effects.hpp"
#include "test_framework.hpp"

using htn::EffectLibrary;
using htn::EffectSet;
using htn::EffectSetId;
using htn::EffectType;
using htn::Status;

namespace {

EffectSet empty(std::string_view name, EffectType type) {
    EffectSet out;
    htn::ErrorInfo error;
    EffectSet::make(name, static_cast<int32_t>(type), {}, out, error);
    return out;
}

EffectLibrary library_of(std::initializer_list<EffectSet> sets) {
    EffectLibrary library;
    EffectSetId id = -1;
    htn::ErrorInfo error;
    for (const EffectSet& set : sets) {
        library.add(set, id, error);
    }
    return library;
}

}  // namespace

HTN_TEST(Constructor_DuplicateName_ThrowsArgumentException) {
    EffectLibrary library;
    EffectSetId id = -1;
    htn::ErrorInfo error;
    library.add(empty("Shoot", EffectType::PlanOnly), id, error);
    const Status status = library.add(empty("Shoot", EffectType::PlanAndExecute), id, error);
    HTN_CHECK(status == Status::Argument && error.argument == htn::ArgumentKind::Library
              && error.group_kind == htn::GroupKind::EffectSet && error.message == "Duplicate effect set name 'Shoot'"
              && library.size() == 1);
}

HTN_TEST(TryGet_KnownName_ReturnsSet) {
    const EffectLibrary library = library_of({empty("Shoot", EffectType::PlanOnly)});
    const EffectSetId found = library.find("Shoot");
    HTN_CHECK(found == 0 && library.at(found).equals(empty("Shoot", EffectType::PlanOnly)));
}

HTN_TEST(Get_UnknownName_ThrowsKeyNotFoundException) {
    const EffectLibrary empty_library;
    EffectSetId id = -1;
    htn::ErrorInfo error;
    const Status status = empty_library.get("Shoot", id, error);
    HTN_CHECK(status == Status::NotFound && error.message == "No effect set named 'Shoot'");
}

HTN_TEST(EffectSets_AfterConstruction_KeepGivenOrder) {
    const EffectLibrary library =
        library_of({empty("Zeta", EffectType::PlanOnly), empty("Alpha", EffectType::PlanOnly)});
    HTN_CHECK(library.at(0).name() == "Zeta" && library.at(1).name() == "Alpha");
}

HTN_TEST(Empty_Count_IsZero) { HTN_CHECK(EffectLibrary().size() == 0); }

HTN_TEST(TryGet_NameDifferingInCase_ReturnsFalse) {
    HTN_CHECK(library_of({empty("Shoot", EffectType::PlanOnly)}).find("shoot") == -1);
}
