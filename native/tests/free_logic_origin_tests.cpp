// Port of HtnGraph.Tests.FreeLogicOriginTests (#59). Not ported: ForLambda_NullFile and
// ForClass_NullType (C#-only API: the native origin takes text, never null).
#include <string>

#include "htn/free_logic.hpp"
#include "test_framework.hpp"

using htn::FreeLogicOrigin;
using htn::Status;

namespace {

FreeLogicOrigin lambda(std::string_view file, int32_t line) {
    FreeLogicOrigin origin;
    htn::ErrorInfo error;
    FreeLogicOrigin::for_lambda(file, line, origin, error);
    return origin;
}

std::string text(const FreeLogicOrigin& origin) {
    std::string out;
    origin.append_text(out);
    return out;
}

}  // namespace

HTN_TEST(ForLambda_NegativeLine_ThrowsArgumentOutOfRangeException) {
    FreeLogicOrigin origin;
    htn::ErrorInfo error;
    const Status status = FreeLogicOrigin::for_lambda("Domain.cs", -1, origin, error);
    HTN_CHECK(status == Status::Argument && error.argument == htn::ArgumentKind::SourceLine && error.a == -1
              && error.message == "Source line must not be negative");
}

HTN_TEST(HasSourceLocation_FileAndPositiveLine_IsTrue) { HTN_CHECK(lambda("Domain.cs", 3).has_source_location()); }

HTN_TEST(HasSourceLocation_LineZero_IsFalse) { HTN_CHECK(!lambda("Domain.cs", 0).has_source_location()); }

HTN_TEST(ToString_Lambda_UsesFileNameOnly) {
    HTN_CHECK(text(lambda("/src/Game/Assets/Npc/Domain.cs", 42)) == "lambda at Domain.cs:42");
}

HTN_TEST(ToString_UnknownLambda_SaysSourceUnknown) { HTN_CHECK(text(lambda("", 0)) == "lambda (source unknown)"); }

HTN_TEST(ToString_Class_UsesFullTypeName) {
    HTN_CHECK(text(FreeLogicOrigin::for_class("Game.Npc.LowHealth")) == "class Game.Npc.LowHealth");
}

HTN_TEST(Equals_SameFileDifferentLine_IsFalse) { HTN_CHECK(!lambda("Domain.cs", 1).equals(lambda("Domain.cs", 2))); }

HTN_TEST(ForLambda_Path_IsKeptVerbatim) {
    HTN_CHECK(lambda("/src/Game/Domain.cs", 1).source_file() == "/src/Game/Domain.cs");
}

HTN_TEST(Default_Origin_IsAnUnknownLambda) { HTN_CHECK(text(FreeLogicOrigin()) == "lambda (source unknown)"); }
