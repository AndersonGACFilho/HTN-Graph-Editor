#include "Containers/Map.h"
#include "Core/Planning/HtnTestDomains.h"
#include "Misc/AutomationTest.h"
#include "Planning/HtnRandomStrategy.h"

BEGIN_DEFINE_SPEC(FHtnRandomStrategySpec, "HtnGraph.Core.RandomStrategy", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** The orders of Calls calls with every method of Domain, each joined with ", ". */
static TArray<FString> Orders(FHtnRandomStrategy& Strategy, const UE::HtnGraph::Private::PlanningTests::FStrategyDomain& Domain, const int32 Calls)
{
	TArray<FString> Result;
	for (int32 Call = 0; Call < Calls && Domain.IsValid(); ++Call)
	{
		Result.Add(Domain.OrderText(Strategy));
	}
	return Result;
}

/** A draw function returning Values in a cycle and counting its calls (the C# ScriptedRandom). */
static TFunction<double()> Scripted(const TArray<double>& Values, int32* Calls = nullptr)
{
	return [Values, Calls, Next = 0]() mutable
	{
		if (Calls != nullptr)
		{
			++*Calls;
		}
		return Values[Next++ % Values.Num()];
	};
}

END_DEFINE_SPEC(FHtnRandomStrategySpec)

void FHtnRandomStrategySpec::Define()
{
	using namespace UE::HtnGraph::Private::PlanningTests;

	It(TEXT("OrderMethods_SameSeedSameCalls_ReturnsSameOrders"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(5);
		FHtnRandomStrategy First(42);
		FHtnRandomStrategy Second(42);

		TestEqual(TEXT("Orders"), FStrategyDomain::JoinOrders(Orders(First, Domain, 20)), FStrategyDomain::JoinOrders(Orders(Second, Domain, 20)));
	});

	It(TEXT("OrderMethods_DifferentSeeds_ProducesADifferentOrderWithinTwentyCalls"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(5);
		FHtnRandomStrategy First(1);
		FHtnRandomStrategy Second(2);

		TestNotEqual(TEXT("Orders"), FStrategyDomain::JoinOrders(Orders(First, Domain, 20)), FStrategyDomain::JoinOrders(Orders(Second, Domain, 20)));
	});

	It(TEXT("OrderMethods_EqualScores_KeepsDeclarationOrder"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(3);
		FHtnRandomStrategy Strategy(Scripted({0.5}));

		TestEqual(TEXT("Order"), Domain.IsValid() ? Domain.OrderText(Strategy) : Domain.Error, FString(TEXT("pick.m0, pick.m1, pick.m2")));
	});

	It(TEXT("OrderMethods_LowerScoreFirst_SortsAscending"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(3);
		FHtnRandomStrategy Strategy(Scripted({0.9, 0.1, 0.5}));

		TestEqual(TEXT("Order"), Domain.IsValid() ? Domain.OrderText(Strategy) : Domain.Error, FString(TEXT("pick.m1, pick.m2, pick.m0")));
	});

	It(TEXT("OrderMethods_ThreeMethods_DrawsThreeValues"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(3);
		int32 Calls = 0;
		FHtnRandomStrategy Strategy(Scripted({0.5}, &Calls));
		if (Domain.IsValid())
		{
			static_cast<void>(Domain.OrderText(Strategy));
		}

		TestEqual(TEXT("Draws"), Calls, 3);
	});

	It(TEXT("OrderMethods_EmptyList_DrawsNothing"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(0);
		int32 Calls = 0;
		FHtnRandomStrategy Strategy(Scripted({0.5}, &Calls));
		if (Domain.IsValid())
		{
			static_cast<void>(Domain.OrderText(Strategy));
		}

		TestEqual(TEXT("Draws"), Calls, 0);
	});

	It(TEXT("OrderMethods_AnyInput_ReturnsPermutationOfInput"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(5);
		FHtnRandomStrategy Strategy(3);
		bool bAll = Domain.IsValid();
		for (int32 Call = 0; Call < 100 && bAll; ++Call)
		{
			TArray<int32> Ordered;
			static_cast<void>(Strategy.OrderMethods(*Domain.Domain, Domain.Compound, Domain.Methods, 0, Domain.State->GetView(), Ordered));
			TArray<int32> Sorted = Ordered;
			Sorted.Sort();
			bAll = Sorted == Domain.Methods;
		}

		TestTrue(TEXT("Permutations"), bAll);
	});

	It(TEXT("OrderMethods_ManyCalls_FirstPositionIsUniform"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(3);
		FHtnRandomStrategy Strategy(7);
		TMap<int32, int32> Firsts;
		for (int32 Call = 0; Call < 10000 && Domain.IsValid(); ++Call)
		{
			TArray<int32> Ordered;
			static_cast<void>(Strategy.OrderMethods(*Domain.Domain, Domain.Compound, Domain.Methods, 0, Domain.State->GetView(), Ordered));
			++Firsts.FindOrAdd(Ordered[0]);
		}
		bool bUniform = Firsts.Num() == 3;
		for (const TPair<int32, int32>& First : Firsts)
		{
			bUniform = bUniform && First.Value >= 3000 && First.Value <= 3700;
		}

		TestTrue(TEXT("Uniform"), bUniform);
	});

	It(TEXT("GetLastDraws_AfterCall_HasOneDrawPerMethod"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(3);
		FHtnRandomStrategy Strategy(Scripted({0.9, 0.1, 0.5}));
		if (Domain.IsValid())
		{
			static_cast<void>(Domain.OrderText(Strategy));
		}

		TestEqual(TEXT("Draws"), FStrategyDomain::Values(Strategy.GetLastDraws()), FStrategyDomain::Values({0.9, 0.1, 0.5}));
	});

	It(TEXT("OrderMethods_NonEmptyOutput_IsEmptiedFirst"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(2);
		FHtnRandomStrategy Strategy(Scripted({0.5}));
		TArray<int32> Ordered = {9, 9, 9, 9};
		if (Domain.IsValid())
		{
			static_cast<void>(Strategy.OrderMethods(*Domain.Domain, Domain.Compound, Domain.Methods, 0, Domain.State->GetView(), Ordered));
		}

		TestEqual(TEXT("Order"), FStrategyDomain::Indices(Ordered), FStrategyDomain::Indices(Domain.Methods));
	});

	It(TEXT("OrderMethods_Seed42_ReturnsTheCSharpOrders"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(5);
		FHtnRandomStrategy Strategy(42);

		// The C# RandomStrategy(42) on the same five methods (computed on .NET 10; Unity's Mono gives the same).
		TestEqual(TEXT("Orders"), FStrategyDomain::JoinOrders(Orders(Strategy, Domain, 3)),
		          FString(TEXT("pick.m2, pick.m1, pick.m4, pick.m3, pick.m0 | pick.m3, pick.m0, pick.m2, pick.m1, pick.m4 | pick.m0, pick.m1, pick.m3, pick.m4, pick.m2")));
	});

	It(TEXT("GetLastDraws_Seed42_AreTheSystemRandomDraws"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(3);
		FHtnRandomStrategy Strategy(42);
		if (Domain.IsValid())
		{
			static_cast<void>(Domain.OrderText(Strategy));
		}

		TestEqual(TEXT("Draws"), FStrategyDomain::Values(Strategy.GetLastDraws()), FStrategyDomain::Values({0.6681064659115423, 0.14090729837348093, 0.12551828945312568}));
	});
}
