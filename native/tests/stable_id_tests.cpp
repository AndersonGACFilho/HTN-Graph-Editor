// Stable IDs (#11 rules 2 to 6, C# StableIdTests): the grammar, names to segments and qualification.
#include <string>

#include "htn/stable_id.hpp"
#include "test_framework.hpp"

using htn::StableId;
using htn::Status;

namespace {

std::string from_name(const char* name) {
    std::string out;
    htn::ErrorInfo error;
    return StableId::from_name(name, out, error) == Status::Ok ? out : "<" + error.message + ">";
}

}  // namespace

HTN_TEST(IsValidSegment_LowercaseWithUnderscore_IsTrue) { HTN_CHECK(StableId::is_valid_segment("acquire_key")); }

HTN_TEST(IsValidSegment_LeadingDigit_IsFalse) { HTN_CHECK(!StableId::is_valid_segment("2nd")); }

HTN_TEST(IsValidTaskId_QualifiedPath_IsTrue) { HTN_CHECK(StableId::is_valid_task_id("combat/attack")); }

HTN_TEST(IsValidMethodId_SpecFormat_IsTrue) { HTN_CHECK(StableId::is_valid_method_id("ensure_has_key.acquire_key")); }

HTN_TEST(IsValidMethodId_Qualified_IsTrue) { HTN_CHECK(StableId::is_valid_method_id("combat/attack.shoot")); }

HTN_TEST(IsValidMethodId_Uppercase_IsFalse) { HTN_CHECK(!StableId::is_valid_method_id("Attack.Fire")); }

HTN_TEST(IsValidMethodId_NoDot_IsFalse) { HTN_CHECK(!StableId::is_valid_method_id("attack")); }

HTN_TEST(FromName_TwoWords_JoinsWithUnderscore) { HTN_CHECK(from_name("Get C") == "get_c"); }

HTN_TEST(FromName_Accents_RemovesDiacritics) { HTN_CHECK(from_name("J\xC3\xA1 tem A e B") == "ja_tem_a_e_b"); }

HTN_TEST(FromName_Punctuation_Trimmed) { HTN_CHECK(from_name("Atacar!") == "atacar"); }

HTN_TEST(FromName_RunOfSeparators_CollapsesToOneUnderscore) {
    HTN_CHECK(from_name("Ensure  door-open") == "ensure_door_open");
}

HTN_TEST(FromName_LeadingDigit_ThrowsArgumentException) {
    std::string out;
    htn::ErrorInfo error;
    HTN_CHECK(StableId::from_name("2nd try", out, error) == Status::Argument
              && error.message == "Cannot derive a stable ID from the name '2nd try'");
}

HTN_TEST(FromName_OnlySymbols_ThrowsArgumentException) {
    std::string out;
    htn::ErrorInfo error;
    HTN_CHECK(StableId::from_name("!!!", out, error) == Status::Argument && error.argument == htn::ArgumentKind::Name);
}

HTN_TEST(Qualify_MethodId_PrefixesWithSlash) {
    std::string out;
    htn::ErrorInfo error;
    StableId::qualify("combat", "attack.shoot", out, error);
    HTN_CHECK(out == "combat/attack.shoot");
}

HTN_TEST(Qualify_InvalidPrefix_ThrowsArgumentException) {
    std::string out;
    htn::ErrorInfo error;
    HTN_CHECK(StableId::qualify("Combat", "attack.shoot", out, error) == Status::Argument
              && error.argument == htn::ArgumentKind::Prefix
              && error.message == "Invalid qualifier 'Combat': expected a task ID");
}

// Decomposition beyond the worked examples: decomposed marks, a mark between letters, Kelvin and
// Angstrom signs (canonical singletons), a mark outside the BMP (two surrogates in C#, a separator).
HTN_TEST(FromName_DecomposedMark_IsDropped) { HTN_CHECK(from_name("Je\xCC\x81") == "je"); }

HTN_TEST(FromName_MarkBetweenLetters_JoinsThem) {
    HTN_CHECK(from_name("a\xCC\x81"
                        "b")
              == "ab");
}

HTN_TEST(FromName_KelvinAndAngstromSigns_DecomposeToLetters) {
    HTN_CHECK(from_name("\xE2\x84\xAA\xE2\x84\xAB") == "ka");
}

HTN_TEST(FromName_SupplementaryMark_Separates) {
    HTN_CHECK(from_name("a\xF0\x9D\x85\xA7"
                        "b")
              == "a_b");
}

HTN_TEST(FromName_InvalidUtf8_Separates) {
    HTN_CHECK(from_name("a\xFF"
                        "b")
              == "a_b");
}
