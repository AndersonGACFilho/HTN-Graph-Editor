// Port of HtnGraph.Tests.Effects.EffectSetTests (#10). Not ported: Named_NullDefine (C#-only API).
// The last cases cover an undefined type and allocation of a set's application after warm-up.
#include <cstdint>
#include <optional>

#include "htn/effects.hpp"
#include "htn/world_state.hpp"
#include "allocation_counter.hpp"
#include "logic_support.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::EffectListBuilder;
using htn::EffectOp;
using htn::EffectSet;
using htn::EffectType;
using htn::Status;
using htn::WorldState;
using htn_test::b;
using htn_test::i;
using htn_test::named;

namespace {

// Keys a (0), b (1), x (2), y (3), missing (4), Ammo (5), WeaponReady (6).
const htn::Symbols& symbols() {
    static const htn::Symbols value = htn_test::symbols_with({"a", "b", "x", "y", "missing", "Ammo", "WeaponReady"});
    return value;
}

constexpr htn::KeyId kA = 0;
constexpr htn::KeyId kB = 1;
constexpr htn::KeyId kX = 2;
constexpr htn::KeyId kY = 3;
constexpr htn::KeyId kMissing = 4;
constexpr htn::KeyId kAmmo = 5;
constexpr htn::KeyId kWeaponReady = 6;

EffectListBuilder builder() { return EffectListBuilder(symbols()); }

EffectSet empty(std::string_view name, EffectType type) {
    EffectSet out;
    htn::ErrorInfo error;
    EffectSet::make(name, static_cast<int32_t>(type), {}, out, error);
    return out;
}

Status apply(const EffectSet& effect_set, WorldState& state) {
    htn::ErrorInfo error;
    return effect_set.apply(state, nullptr, error);
}

}  // namespace

HTN_TEST(Apply_TwoEffects_AppliesInOrder) {
    WorldState state(symbols());
    apply(named("s", EffectType::PlanOnly, builder().set(kA, i(1)).set(kB, i(2))), state);
    HTN_CHECK(state.to_string() == "WorldState(a: 1, b: 2)");
}

HTN_TEST(Apply_TwoEffectsOnSameKey_AppliesSequentially) {
    WorldState state(symbols());
    state.set(kX, i(1));
    apply(named("s", EffectType::PlanOnly, builder().add(kX, i(1)).multiply(kX, i(2))), state);
    HTN_CHECK(state.find(kX)->strict_equals(i(4)));
}

HTN_TEST(Apply_SecondEffectThrows_KeepsFirstWrite) {
    WorldState state(symbols());
    const Status status = apply(named("s", EffectType::PlanOnly, builder().set(kA, i(1)).add(kMissing, i(1))), state);
    HTN_CHECK(status == Status::MissingKey && state.has(kA));
}

HTN_TEST(Apply_InsideRolledBackTrial_RestoresState) {
    WorldState state(symbols());
    state.set(kX, i(1));
    {
        const htn::Trial trial(state);
        apply(named("s", EffectType::PlanOnly, builder().add(kX, i(1)).set(kY, b(true))), state);
    }
    HTN_CHECK(state.to_string() == "WorldState(x: 1)");
}

HTN_TEST(Constructor_BlankName_ThrowsArgumentException) {
    EffectSet out;
    htn::ErrorInfo error;
    const Status status = EffectSet::make(" ", static_cast<int32_t>(EffectType::PlanOnly), {}, out, error);
    HTN_CHECK(status == Status::Argument && error.argument == htn::ArgumentKind::Name
              && error.message == "Effect set name must not be empty");
}

HTN_TEST(Constructor_NoEffects_IsAllowed) { HTN_CHECK(empty("Nothing", EffectType::PlanOnly).effects().empty()); }

HTN_TEST(AppliesAtExecution_PlanOnly_IsFalse) { HTN_CHECK(!empty("s", EffectType::PlanOnly).applies_at_execution()); }

HTN_TEST(AppliesAtExecution_PlanAndExecute_IsTrue) {
    HTN_CHECK(empty("s", EffectType::PlanAndExecute).applies_at_execution());
}

HTN_TEST(Named_TwoBuilderCalls_CreatesEffectsInOrder) {
    const EffectSet set = named("Shoot", EffectType::PlanAndExecute, builder().add(kAmmo, i(-1)).negate(kWeaponReady));
    const auto effects = set.effects();
    HTN_CHECK(effects.size() == 2 && htn::equals(effects[0], htn_test::effect(symbols(), kAmmo, EffectOp::Add, i(-1)))
              && htn::equals(effects[1], htn_test::effect(symbols(), kWeaponReady, EffectOp::Not, htn::Value())));
}

HTN_TEST(Equals_SameNameDifferentType_IsFalse) {
    HTN_CHECK(!empty("s", EffectType::PlanOnly).equals(empty("s", EffectType::PlanAndExecute)));
}

HTN_TEST(Constructor_UndefinedType_IsArgumentWithTheType) {
    EffectSet out;
    htn::ErrorInfo error;
    const Status status = EffectSet::make("s", 9, {}, out, error);
    HTN_CHECK(status == Status::Argument && error.argument == htn::ArgumentKind::Type && error.a == 9
              && error.message == "Invalid effect type");
}

HTN_TEST(Named_FailedBuilder_ReturnsItsFirstFailure) {
    EffectListBuilder failed = builder();
    failed.set(kA, i(1)).divide(kA, i(0)).add(kB, b(true));
    EffectSet out;
    htn::ErrorInfo error;
    const Status status = EffectSet::make(" ", 9, failed, out, error);
    HTN_CHECK(status == Status::Argument && error.message == "Operator '/' on key 'a' would divide by zero.");
}

HTN_TEST(Apply_EffectSetOnExistingKeys_DoesNotAllocate) {
    const EffectSet set =
        named("s", EffectType::PlanOnly, builder().add(kAmmo, i(-1), i(10)).negate(kWeaponReady).set(kA, i(1)));
    WorldState state(symbols());
    state.set(kAmmo, i(5));
    state.set(kWeaponReady, b(true));
    apply(set, state);
    const int64_t before = htn_test::allocation_count();
    apply(set, state);
    HTN_CHECK(htn_test::allocation_count() == before);
}
