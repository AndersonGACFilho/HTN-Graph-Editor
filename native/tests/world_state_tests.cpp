// Port of HtnGraph.Tests.World.WorldStateTests (#8). Keys are interned key ids of a domain's
// symbols. Not ported, as #60 lists: Set_NullKey and Indexer_AbsentKey (C#-only API; find()
// returns nullptr). Set_EmptyKey and ContainsKey_KeysDifferingInCase hold in the native core
// (keys are any UTF-8 text, compared byte for byte), so they are ported.
#include <string>
#include <vector>

#include "htn/world_state.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::Entry;
using htn::Status;
using htn::Trial;
using htn::WorldState;
using htn_test::b;
using htn_test::f;
using htn_test::i;
using htn_test::symbols_with;

namespace {

std::vector<std::string> entry_keys(const WorldState& state) {
    std::vector<Entry> entries;
    state.entries(entries);
    std::vector<std::string> keys;
    for (const Entry& entry : entries) {
        keys.emplace_back(state.symbols().keys.text(entry.key));
    }
    return keys;
}

}  // namespace

HTN_TEST(Set_NewKey_ContainsKey) {
    const htn::Symbols symbols = symbols_with({"ammo"});
    WorldState state(symbols);
    state.set(0, i(3));
    HTN_CHECK(state.has(0));
}

HTN_TEST(Set_ExistingKey_OverwritesValue) {
    const htn::Symbols symbols = symbols_with({"ammo"});
    WorldState state(symbols);
    state.set(0, i(3));
    state.set(0, i(2));
    HTN_CHECK(state.find(0)->strict_equals(i(2)));
}

HTN_TEST(Set_EmptyKey_IsAllowed) {
    const htn::Symbols symbols = symbols_with({""});
    WorldState state(symbols);
    state.set(symbols.keys.find(""), b(true));
    HTN_CHECK(state.has(symbols.keys.find("")));
}

HTN_TEST(TryGetValue_AbsentKey_ReturnsFalse) {
    const htn::Symbols symbols = symbols_with({"missing"});
    const WorldState state(symbols);
    htn::Value value;
    HTN_CHECK(!state.try_get(0, value));
}

HTN_TEST(ContainsKey_KeysDifferingInCase_AreDistinct) {
    const htn::Symbols symbols = symbols_with({"Key", "key"});
    WorldState state(symbols);
    state.set(symbols.keys.find("Key"), i(1));
    HTN_CHECK(!state.has(symbols.keys.find("key")));
}

HTN_TEST(Constructor_DuplicateKeys_ThrowsArgumentException) {
    const htn::Symbols symbols = symbols_with({"a"});
    WorldState state(symbols);
    const Entry entries[] = {{0, i(1)}, {0, i(2)}};
    HTN_CHECK(state.set_entries(entries) == Status::Argument);
}

HTN_TEST(Copy_LaterWriteToCopy_LeavesOriginalUnchanged) {
    const htn::Symbols symbols = symbols_with({"a"});
    WorldState state(symbols);
    state.set(0, i(1));
    WorldState copy(symbols);
    copy.assign(state);
    copy.set(0, i(2));
    HTN_CHECK(state.find(0)->strict_equals(i(1)));
}

HTN_TEST(Copy_DuringTrial_CopiesUncommittedValues) {
    const htn::Symbols symbols = symbols_with({"a"});
    WorldState state(symbols);
    state.set(0, i(1));
    Trial trial(state);
    state.set(0, i(2));
    WorldState copy(symbols);
    copy.assign(state);
    HTN_CHECK(copy.find(0)->strict_equals(i(2)));
}

HTN_TEST(Copy_DuringTrial_HasNoOpenTrial) {
    const htn::Symbols symbols = symbols_with({"a"});
    WorldState state(symbols);
    Trial trial(state);
    WorldState copy(symbols);
    copy.assign(state);
    HTN_CHECK(copy.trial_depth() == 0);
}

HTN_TEST(GetEntries_UnorderedInsertion_ReturnsOrdinalOrder) {
    const htn::Symbols symbols = symbols_with({"b", "a", "B"});
    WorldState state(symbols);
    state.set(symbols.keys.find("b"), i(1));
    state.set(symbols.keys.find("a"), i(1));
    state.set(symbols.keys.find("B"), i(1));
    HTN_CHECK(entry_keys(state) == (std::vector<std::string>{"B", "a", "b"}));
}

HTN_TEST(ContentEquals_SameEntries_IsTrue) {
    const htn::Symbols symbols = symbols_with({"a"});
    WorldState first(symbols);
    first.set(0, i(1));
    WorldState second(symbols);
    second.set(0, i(1));
    HTN_CHECK(first.content_equals(second));
}

HTN_TEST(ContentEquals_IntAndEqualFloat_IsFalse) {
    const htn::Symbols symbols = symbols_with({"a"});
    WorldState first(symbols);
    first.set(0, i(1));
    WorldState second(symbols);
    second.set(0, f(1.0));
    HTN_CHECK(!first.content_equals(second));
}

HTN_TEST(ToString_TwoKeys_ListsInOrdinalOrder) {
    const htn::Symbols symbols = symbols_with({"b", "a"});
    WorldState state(symbols);
    state.set(symbols.keys.find("b"), b(true));
    state.set(symbols.keys.find("a"), i(1));
    HTN_CHECK(state.to_string() == "WorldState(a: 1, b: true)");
}

HTN_TEST(Version_EachSet_Increments) {
    const htn::Symbols symbols = symbols_with({"a"});
    WorldState state(symbols);
    state.set(0, i(1));
    state.set(0, i(1));
    HTN_CHECK(state.version() == 2);
}

HTN_TEST(Version_RollbackWithWrites_IncrementsOnce) {
    const htn::Symbols symbols = symbols_with({"a", "b"});
    WorldState state(symbols);
    {
        Trial trial(state);
        state.set(0, i(1));
        state.set(1, i(2));
    }
    HTN_CHECK(state.version() == 3);
}

HTN_TEST(Version_RollbackWithoutWrites_IsUnchanged) {
    const htn::Symbols symbols = symbols_with({"a"});
    WorldState state(symbols);
    state.set(0, i(1));
    state.close_trial(state.begin_trial());
    HTN_CHECK(state.version() == 1);
}

HTN_TEST(Version_Copy_StartsAtZero) {
    const htn::Symbols symbols = symbols_with({"a"});
    WorldState state(symbols);
    state.set(0, i(1));
    WorldState copy(symbols);
    copy.assign(state);
    HTN_CHECK(copy.version() == 0);
}

// Native additions.
HTN_TEST(Constructor_DuplicateKeys_MessageNamesTheKeyAndWritesNothing) {
    const htn::Symbols symbols = symbols_with({"a", "b"});
    WorldState state(symbols);
    const Entry entries[] = {{1, i(1)}, {0, i(1)}, {0, i(2)}};
    state.set_entries(entries);
    HTN_CHECK(state.last_error().message == "Duplicate world state key 'a'" && state.count() == 0);
}

HTN_TEST(Constructor_Entries_VersionEqualsTheEntryCount) {
    const htn::Symbols symbols = symbols_with({"a", "b"});
    WorldState state(symbols);
    const Entry entries[] = {{1, i(1)}, {0, b(false)}};
    HTN_CHECK(state.set_entries(entries) == Status::Ok && state.version() == 2 && state.count() == 2);
}

HTN_TEST(GetEntries_SupplementaryAndHighBmpKeys_UsesUtf16Order) {
    // U+1F600 (surrogates D83D DE00) sorts before U+FF21 in UTF-16 order, after it in UTF-8.
    const htn::Symbols symbols = symbols_with({"\xEF\xBC\xA1", "\xF0\x9F\x98\x80", "z"});
    WorldState state(symbols);
    for (htn::KeyId key = 0; key < 3; ++key) {
        state.set(key, i(1));
    }
    HTN_CHECK(entry_keys(state) == (std::vector<std::string>{"z", "\xF0\x9F\x98\x80", "\xEF\xBC\xA1"}));
}

HTN_TEST(ToString_StringAndFloat_UseTheCoreText) {
    const htn::Symbols symbols = symbols_with({"name", "speed"}, {"bob"});
    WorldState state(symbols);
    state.set_string(0, "bob");
    state.set(1, f(0.5));
    HTN_CHECK(state.to_string() == "WorldState(name: bob, speed: 0.5)");
}

HTN_TEST(ToString_Empty_IsWorldStateWithNoEntries) {
    const htn::Symbols symbols = symbols_with({"a"});
    const WorldState state(symbols);
    HTN_CHECK(state.to_string() == "WorldState()");
}

HTN_TEST(Count_AfterRollbackOfCreatedKey_IsZero) {
    const htn::Symbols symbols = symbols_with({"a"});
    WorldState state(symbols);
    {
        Trial trial(state);
        state.set(0, i(1));
    }
    HTN_CHECK(state.count() == 0);
}
