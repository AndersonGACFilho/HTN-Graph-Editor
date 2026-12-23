// String interning (#60): the domain's frozen pool of literals, each state's overflow pool for
// run-time text, ids equal for equal text within a state, and copies that keep ids and reuse
// capacity.
#include <memory>
#include <optional>
#include <string>

#include "allocation_counter.hpp"
#include "htn/conditions.hpp"
#include "htn/builder.hpp"
#include "htn/domain.hpp"
#include "htn/planner.hpp"
#include "htn/string_pool.hpp"
#include "htn/world_state.hpp"
#include "test_framework.hpp"

using htn::DomainRecorder;
using htn::Status;
using htn::StringId;
using htn::Value;
using htn::WorldState;

namespace {

std::unique_ptr<htn::Domain> built(DomainRecorder& recorder) {
    std::unique_ptr<htn::Domain> domain;
    recorder.build(domain);
    return domain;
}

}  // namespace

HTN_TEST(InternString_SameText_ReturnsSameId) {
    DomainRecorder domain("D", std::nullopt);
    StringId first = -1;
    StringId second = -1;
    domain.intern_string("guard", first);
    domain.intern_string("guard", second);
    HTN_CHECK(first == second && first == 0);
}

HTN_TEST(SetString_RuntimeText_EqualsDomainLiteral) {
    DomainRecorder domain("D", std::nullopt);
    htn::KeyId role = -1;
    StringId guard = -1;
    domain.intern_key("role", role);
    domain.intern_string("guard", guard);
    const auto frozen = built(domain);
    WorldState state(frozen->symbols());
    const std::string sensed = std::string("gu") + "ard";
    state.set_string(role, sensed);
    bool equal = false;
    htn::ErrorInfo error;
    htn::compare_values(*state.find(role), htn::ConditionOp::Equal, Value::from_string(guard), equal, error);
    HTN_CHECK(equal && state.find(role)->as_string() == guard);
}

HTN_TEST(CopyState_WithOverflowStrings_KeepsIds) {
    DomainRecorder domain("D", std::nullopt);
    htn::KeyId name = -1;
    StringId literal = -1;
    domain.intern_key("name", name);
    domain.intern_string("literal", literal);
    const auto frozen = built(domain);
    WorldState state(frozen->symbols());
    StringId bob = -1;
    StringId alice = -1;
    state.intern_string("bob", bob);
    state.intern_string("alice", alice);
    state.set(name, Value::from_string(alice));
    WorldState copy(frozen->symbols());
    copy.assign(state);
    HTN_CHECK(copy.find(name)->as_string() == alice && copy.string_text(alice) == "alice"
              && copy.find_string("bob") == bob);
}

HTN_TEST(InternString_RuntimeText_GetsIdAboveDomainLiterals) {
    DomainRecorder domain("D", std::nullopt);
    StringId literal = -1;
    domain.intern_string("a", literal);
    domain.intern_string("b", literal);
    const auto frozen = built(domain);
    WorldState state(frozen->symbols());
    StringId runtime = -1;
    state.intern_string("c", runtime);
    HTN_CHECK(runtime == 2 && state.is_string(runtime) && !state.is_string(runtime + 1));
}

HTN_TEST(InternString_AfterFreeze_IsFrozen) {
    DomainRecorder domain("D", std::nullopt);
    const auto frozen = built(domain);
    StringId id = -1;
    HTN_CHECK(domain.intern_string("late", id) == Status::Frozen);
}

HTN_TEST(ContentEquals_SameTextInternedInOtherOrder_IsTrue) {
    DomainRecorder domain("D", std::nullopt);
    htn::KeyId name = -1;
    domain.intern_key("name", name);
    const auto frozen = built(domain);
    WorldState first(frozen->symbols());
    first.set_string(name, "x");
    WorldState second(frozen->symbols());
    StringId unused = -1;
    second.intern_string("y", unused);
    second.set_string(name, "x");
    HTN_CHECK(first.find(name)->as_string() != second.find(name)->as_string() && first.content_equals(second));
}

HTN_TEST(AssignState_WithOverflowStrings_DoesNotAllocateAfterWarmUp) {
    DomainRecorder domain("D", std::nullopt);
    htn::KeyId name = -1;
    domain.intern_key("name", name);
    const auto frozen = built(domain);
    WorldState state(frozen->symbols());
    for (const char* text : {"one", "two", "three", "a longer text than any small-string buffer holds"}) {
        state.set_string(name, text);
    }
    WorldState work(frozen->symbols());
    work.assign(state);
    work.set_string(name, "written while planning");
    const int64_t before = htn_test::allocation_count();
    work.assign(state);
    HTN_CHECK(htn_test::allocation_count() == before && work.content_equals(state));
}

HTN_TEST(Plan_StateWithOverflowStrings_DoesNotAllocateAfterWarmUp) {
    htn::DomainBuilder builder("D");
    const htn::KeyId role = builder.key("role");
    const Value guard = builder.text("guard");
    builder.compound("watch").method("Patrol").action("patrol").condition(
        "Is guard", [&](htn::ConditionListBuilder& c) { c.is(role, guard); });
    std::unique_ptr<htn::Domain> frozen;
    builder.build(frozen);
    WorldState state(frozen->symbols());
    StringId sensed = -1;
    state.intern_string("thief", sensed);
    state.set_string(role, "guard");
    htn::Planner planner(*frozen, htn::Planner::kDefaultDepth);
    const htn::TaskRef roots[] = {htn::TaskRef{htn::TaskKind::Primitive, frozen->find_primitive("patrol")}};
    planner.plan(state, roots);
    const int64_t before = htn_test::allocation_count();
    const Status status = planner.plan(state, roots);
    HTN_CHECK(status == Status::Ok && htn_test::allocation_count() == before);
}

HTN_TEST(StringPool_ManyTexts_FindsEach) {
    htn::StringPool pool(7);
    bool found = true;
    for (int k = 0; k < 100; ++k) {
        int32_t id = -1;
        pool.intern(std::to_string(k), id);
        found = found && id == 7 + k;
    }
    for (int k = 0; k < 100; ++k) {
        found = found && pool.find(std::to_string(k)) == 7 + k && pool.text(7 + k) == std::to_string(k);
    }
    HTN_CHECK(found && pool.find("100") == -1);
}
