#include "Core/Planning/HtnTestDomains.h"
#include "Misc/AutomationTest.h"
#include "Planning/HtnDepthFirstStrategy.h"

BEGIN_DEFINE_SPEC(FHtnDepthFirstStrategySpec, "HtnGraph.Core.DepthFirstStrategy", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnDepthFirstStrategySpec)

void FHtnDepthFirstStrategySpec::Define()
{
	using namespace UE::HtnGraph::Private::PlanningTests;

	It(TEXT("OrderMethods_ThreeMethods_KeepsPortOrder"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(3);
		FHtnDepthFirstStrategy Strategy;

		TestEqual(TEXT("Order"), Domain.IsValid() ? Domain.OrderText(Strategy) : Domain.Error, FString(TEXT("pick.m0, pick.m1, pick.m2")));
	});

	It(TEXT("OrderMethods_EmptyList_ReturnsEmpty"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(0);
		FHtnDepthFirstStrategy Strategy;

		TestEqual(TEXT("Order"), Domain.IsValid() ? Domain.OrderText(Strategy) : Domain.Error, FString());
	});

	It(TEXT("OrderMethods_NonEmptyOutput_IsEmptiedFirst"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(2);
		FHtnDepthFirstStrategy Strategy;
		TArray<int32> Ordered = {7, 7, 7};
		if (Domain.IsValid())
		{
			static_cast<void>(Strategy.OrderMethods(*Domain.Domain, Domain.Compound, Domain.Methods, 0, Domain.State->GetView(), Ordered));
		}

		TestEqual(TEXT("Order"), FStrategyDomain::Indices(Ordered), FStrategyDomain::Indices(Domain.Methods));
	});

	It(TEXT("OrderMethods_MethodOutsideTheDomain_ReturnsInvalidArgumentError"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(2);
		FHtnDepthFirstStrategy Strategy;
		const TArray<int32> Input = {0, 9};

		TestTrue(TEXT("Error"), Domain.IsValid() && Domain.OrderText(Strategy, &Input).StartsWith(TEXT("InvalidArgument")));
	});
}
