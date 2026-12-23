#include "Domain/HtnStableId.h"
#include "Misc/AutomationTest.h"

BEGIN_DEFINE_SPEC(FHtnNativeStableIdSpec, "HtnGraph.Core.NativeStableId", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** The derived ID, or the error text. */
static FString FromNameText(const TCHAR* Name)
{
	const THtnResult<FName> Result = FHtnStableId::FromName(Name);
	return Result.HasError() ? Result.GetError().ToString() : Result.GetValue().ToString();
}

END_DEFINE_SPEC(FHtnNativeStableIdSpec)

void FHtnNativeStableIdSpec::Define()
{
	It(TEXT("FromName_DiacriticsAndSpaces_ReturnsSegment"), [this]()
	{
		TestEqual(TEXT("ID"), FromNameText(TEXT("Já tem A e B")), FString(TEXT("ja_tem_a_e_b")));
	});

	It(TEXT("FromName_LatinExtendedA_RemovesDiacritics"), [this]()
	{
		TestEqual(TEXT("ID"), FromNameText(TEXT("Šárka")), FString(TEXT("sarka")));
	});

	It(TEXT("FromName_LeadingDigit_ReturnsInvalidArgumentError"), [this]()
	{
		TestEqual(TEXT("Error"), FromNameText(TEXT("2nd try")), FString(TEXT("InvalidArgument: Cannot derive a stable ID from the name '2nd try'")));
	});

	It(TEXT("Qualify_TaskAndMethod_PrefixesTheId"), [this]()
	{
		const THtnResult<FName> Result = FHtnStableId::Qualify(TEXT("combat"), TEXT("attack.shoot"));

		TestEqual(TEXT("ID"), Result.HasValue() ? Result.GetValue() : NAME_None, FName(TEXT("combat/attack.shoot")));
	});
}
