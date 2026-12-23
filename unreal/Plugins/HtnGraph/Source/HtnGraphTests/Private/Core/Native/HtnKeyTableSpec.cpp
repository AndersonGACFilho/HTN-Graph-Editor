#include "Core/Native/HtnNativeTestDomains.h"
#include "Misc/AutomationTest.h"
#include "Native/HtnKeyTable.h"

BEGIN_DEFINE_SPEC(FHtnKeyTableSpec, "HtnGraph.Core.KeyTable", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnKeyTableSpec)

void FHtnKeyTableSpec::Define()
{
	using namespace UE::HtnGraph::Private::NativeTests;

	It(TEXT("SameName_ReturnsSameId"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Key(TEXT("ammo"));
		const int32 First = Builder.Key(TEXT("health"));

		TestEqual(TEXT("Id"), Builder.Key(TEXT("health")), First);
	});

	It(TEXT("UnknownName_ReturnsNone"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Key(TEXT("ammo"));
		FString Error;
		const TSharedPtr<const FHtnNativeDomain> Domain = BuildOrNull(Builder, Error);

		TestEqual(TEXT("Id"), Domain.IsValid() ? Domain->GetKeys().Find(TEXT("health")) : -2, INDEX_NONE);
	});

	It(TEXT("Id_RoundTripsToName"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Key(TEXT("ammo"));
		const int32 Id = Builder.Key(TEXT("health"));
		FString Error;
		const TSharedPtr<const FHtnNativeDomain> Domain = BuildOrNull(Builder, Error);

		TestEqual(TEXT("Name"), Domain.IsValid() ? Domain->GetKeys().GetName(Id) : FName(*Error), FName(TEXT("health")));
	});
}
