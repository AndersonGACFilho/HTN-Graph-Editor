#include "Containers/Map.h"
#include "Core/Planning/HtnTestDomains.h"
#include "Misc/AutomationTest.h"
#include "Planning/HtnDeclaredHeuristicStrategy.h"

#include <limits>

BEGIN_DEFINE_SPEC(FHtnDeclaredHeuristicStrategySpec, "HtnGraph.Core.DeclaredHeuristicStrategy", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** A strategy with constant scores (the C# Scores helper). */
static FHtnDeclaredHeuristicStrategy Scores(std::initializer_list<TPair<const TCHAR*, double>> Entries)
{
	TMap<FName, FHtnMethodScore> Map;
	for (const TPair<const TCHAR*, double>& Entry : Entries)
	{
		Map.Add(FName(Entry.Key), FHtnMethodScores::Constant(Entry.Value));
	}
	return FHtnDeclaredHeuristicStrategy(Map);
}

/** Orders every method of a "pick" domain with MethodCount methods. */
static FString Order(FHtnDeclaredHeuristicStrategy& Strategy, const int32 MethodCount)
{
	const UE::HtnGraph::Private::PlanningTests::FStrategyDomain Domain = UE::HtnGraph::Private::PlanningTests::FStrategyDomain::Pick(MethodCount);
	return Domain.IsValid() ? Domain.OrderText(Strategy) : Domain.Error;
}

/** A score function that counts its calls, records Tag and returns Value. */
static FHtnMethodScore Recording(const double Value, int32* Calls, TArray<FString>* Seen = nullptr, const TCHAR* Tag = TEXT(""))
{
	return FHtnMethodScore([Value, Calls, Seen, Tag](const FHtnNativeWorldStateView&) -> THtnResult<double>
	{
		if (Calls != nullptr)
		{
			++*Calls;
		}
		if (Seen != nullptr)
		{
			Seen->Add(Tag);
		}
		return MakeValue(Value);
	});
}

END_DEFINE_SPEC(FHtnDeclaredHeuristicStrategySpec)

void FHtnDeclaredHeuristicStrategySpec::Define()
{
	using namespace UE::HtnGraph::Private::PlanningTests;

	It(TEXT("OrderMethods_LowerScore_ComesFirst"), [this]()
	{
		FHtnDeclaredHeuristicStrategy Strategy = Scores({{TEXT("pick.m0"), 2.0}, {TEXT("pick.m1"), 1.0}});

		TestEqual(TEXT("Order"), Order(Strategy, 2), FString(TEXT("pick.m1, pick.m0")));
	});

	It(TEXT("OrderMethods_EqualScores_KeepDeclarationOrder"), [this]()
	{
		FHtnDeclaredHeuristicStrategy Strategy = Scores({{TEXT("pick.m0"), 1.0}, {TEXT("pick.m1"), 1.0}});

		TestEqual(TEXT("Order"), Order(Strategy, 2), FString(TEXT("pick.m0, pick.m1")));
	});

	It(TEXT("OrderMethods_UndeclaredMethod_ScoresZero"), [this]()
	{
		FHtnDeclaredHeuristicStrategy Strategy = Scores({{TEXT("pick.m0"), 1.0}});

		TestEqual(TEXT("Order"), Order(Strategy, 2), FString(TEXT("pick.m1, pick.m0")));
	});

	It(TEXT("OrderMethods_UndeclaredAndZeroScore_KeepDeclarationOrder"), [this]()
	{
		FHtnDeclaredHeuristicStrategy Strategy = Scores({{TEXT("pick.m1"), 0.0}});

		TestEqual(TEXT("Order"), Order(Strategy, 2), FString(TEXT("pick.m0, pick.m1")));
	});

	It(TEXT("OrderMethods_CaseNineExample_ReturnsWaterBerriesStoneWood"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Named(TEXT("gather"), {TEXT("water"), TEXT("berries"), TEXT("wood"), TEXT("stone")}, {TEXT("forest_distance")});
		if (Domain.IsValid())
		{
			static_cast<void>(Domain.State->Set(TEXT("forest_distance"), FHtnWorldValue::FromInt(2)));
		}
		TMap<FName, FHtnMethodScore> Map;
		Map.Add(TEXT("gather.berries"), FHtnMethodScores::Constant(1));
		Map.Add(TEXT("gather.wood"), FHtnMethodScores::FromKey(TEXT("forest_distance")));
		Map.Add(TEXT("gather.stone"), FHtnMethodScores::Constant(1));
		FHtnDeclaredHeuristicStrategy Strategy(Map);

		TestEqual(TEXT("Order"), Domain.IsValid() ? Domain.OrderText(Strategy) : Domain.Error, FString(TEXT("gather.water, gather.berries, gather.stone, gather.wood")));
	});

	It(TEXT("OrderMethods_StateDependentScore_ReadsSimulatedState"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(2, {TEXT("cost")});
		if (Domain.IsValid())
		{
			static_cast<void>(Domain.State->Set(TEXT("cost"), FHtnWorldValue::FromInt(9)));
		}
		TMap<FName, FHtnMethodScore> Map;
		Map.Add(TEXT("pick.m0"), FHtnMethodScores::FromKey(TEXT("cost")));
		Map.Add(TEXT("pick.m1"), FHtnMethodScores::Constant(5));
		FHtnDeclaredHeuristicStrategy Strategy(Map);

		TestEqual(TEXT("Order"), Domain.IsValid() ? Domain.OrderText(Strategy) : Domain.Error, FString(TEXT("pick.m1, pick.m0")));
	});

	It(TEXT("OrderMethods_NegativeInfinity_ComesFirst"), [this]()
	{
		FHtnDeclaredHeuristicStrategy Strategy = Scores({{TEXT("pick.m0"), std::numeric_limits<double>::infinity()}, {TEXT("pick.m1"), -std::numeric_limits<double>::infinity()}});

		TestEqual(TEXT("Order"), Order(Strategy, 3), FString(TEXT("pick.m1, pick.m2, pick.m0")));
	});

	It(TEXT("OrderMethods_EachScore_EvaluatedOnce"), [this]()
	{
		int32 Calls = 0;
		TMap<FName, FHtnMethodScore> Map;
		Map.Add(TEXT("pick.m0"), Recording(1.0, &Calls));
		Map.Add(TEXT("pick.m1"), Recording(0.0, &Calls));
		FHtnDeclaredHeuristicStrategy Strategy(Map);
		static_cast<void>(Order(Strategy, 2));

		TestEqual(TEXT("Calls"), Calls, 2);
	});

	It(TEXT("OrderMethods_Scores_EvaluatedInDeclarationOrder"), [this]()
	{
		TArray<FString> Seen;
		TMap<FName, FHtnMethodScore> Map;
		Map.Add(TEXT("pick.m1"), Recording(0.0, nullptr, &Seen, TEXT("m1")));
		Map.Add(TEXT("pick.m0"), Recording(1.0, nullptr, &Seen, TEXT("m0")));
		FHtnDeclaredHeuristicStrategy Strategy(Map);
		static_cast<void>(Order(Strategy, 2));

		TestEqual(TEXT("Seen"), FString::Join(Seen, TEXT(", ")), FString(TEXT("m0, m1")));
	});

	It(TEXT("OrderMethods_NaNScore_ReturnsInvalidOperationError"), [this]()
	{
		FHtnDeclaredHeuristicStrategy Strategy = Scores({{TEXT("pick.m0"), std::numeric_limits<double>::quiet_NaN()}});

		TestEqual(TEXT("Error"), Order(Strategy, 1), FString(TEXT("InvalidOperation: Score of method 'pick.m0' is NaN.")));
	});

	It(TEXT("OrderMethods_EmptyList_ReturnsEmpty"), [this]()
	{
		FHtnDeclaredHeuristicStrategy Strategy = Scores({});

		TestEqual(TEXT("Order"), Order(Strategy, 0), FString());
	});

	It(TEXT("Constructor_CallerMutatesDictionary_OrderUnchanged"), [this]()
	{
		TMap<FName, FHtnMethodScore> Map;
		Map.Add(TEXT("pick.m0"), FHtnMethodScores::Constant(2));
		FHtnDeclaredHeuristicStrategy Strategy(Map);
		Map.Add(TEXT("pick.m0"), FHtnMethodScores::Constant(-1));

		TestEqual(TEXT("Order"), Order(Strategy, 2), FString(TEXT("pick.m1, pick.m0")));
	});

	It(TEXT("FindUnknownMethodIds_IdNotInDomain_ReturnsIt"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(2);
		const FHtnDeclaredHeuristicStrategy Strategy = Scores({{TEXT("pick.m0"), 1.0}, {TEXT("pick.zz"), 1.0}});
		const TArray<FName> Unknown = Domain.IsValid() ? Strategy.FindUnknownMethodIds(*Domain.Domain) : TArray<FName>();

		TestTrue(TEXT("Unknown"), Unknown.Num() == 1 && Unknown[0] == FName(TEXT("pick.zz")));
	});

	It(TEXT("FindUnknownMethodIds_AllIdsKnown_ReturnsEmpty"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(2);
		const FHtnDeclaredHeuristicStrategy Strategy = Scores({{TEXT("pick.m0"), 1.0}, {TEXT("pick.m1"), 1.0}});

		TestTrue(TEXT("Unknown"), Domain.IsValid() && Strategy.FindUnknownMethodIds(*Domain.Domain).IsEmpty());
	});

	It(TEXT("GetScoredMethodIds_AfterConstruction_ListsTheDeclaredIds"), [this]()
	{
		const FHtnDeclaredHeuristicStrategy Strategy = Scores({{TEXT("pick.m1"), 1.0}, {TEXT("pick.m0"), 2.0}});
		const TArray<FName> Ids = Strategy.GetScoredMethodIds();

		TestTrue(TEXT("Ids"), Ids.Num() == 2 && Ids[0] == FName(TEXT("pick.m1")) && Ids[1] == FName(TEXT("pick.m0")));
	});

	It(TEXT("GetLastScores_AfterCall_FollowsReturnedOrder"), [this]()
	{
		FHtnDeclaredHeuristicStrategy Strategy = Scores({{TEXT("pick.m0"), 2.0}, {TEXT("pick.m1"), 1.0}});
		static_cast<void>(Order(Strategy, 3));

		TestEqual(TEXT("Scores"), FStrategyDomain::Values(Strategy.GetLastScores()), FStrategyDomain::Values({0.0, 1.0, 2.0}));
	});

	It(TEXT("OrderMethods_ScoreError_ReturnsFirstError"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(3, {TEXT("cost")});
		if (Domain.IsValid())
		{
			static_cast<void>(Domain.State->Set(TEXT("cost"), FHtnWorldValue::FromBool(true)));
		}
		int32 Calls = 0;
		TMap<FName, FHtnMethodScore> Map;
		Map.Add(TEXT("pick.m0"), FHtnMethodScores::FromKey(TEXT("missing")));
		Map.Add(TEXT("pick.m1"), FHtnMethodScores::FromKey(TEXT("cost")));
		Map.Add(TEXT("pick.m2"), Recording(1.0, &Calls));
		FHtnDeclaredHeuristicStrategy Strategy(Map);
		TArray<int32> Ordered;
		const FHtnVoidResult Result = Domain.IsValid()
		                                  ? Strategy.OrderMethods(*Domain.Domain, Domain.Compound, Domain.Methods, 0, Domain.State->GetView(), Ordered)
		                                  : FHtnVoidResult(MakeValue());

		TestTrue(TEXT("Error"), Result.HasError() && Result.GetError().Kind == EHtnErrorKind::MissingWorldKey && Result.GetError().Key == FName(TEXT("missing")) && Result.GetError().Message == TEXT("Score key 'missing' is missing from the world state.") && Calls == 0 && Ordered.IsEmpty());
	});

	It(TEXT("OrderMethods_ScoreFunctionError_ReturnsItsError"), [this]()
	{
		TMap<FName, FHtnMethodScore> Map;
		Map.Add(TEXT("pick.m1"), FHtnMethodScore([](const FHtnNativeWorldStateView&) -> THtnResult<double>
		{
			return MakeError(FHtnError::Make(EHtnErrorKind::InvalidArgument, TEXT("score failed")));
		}));
		FHtnDeclaredHeuristicStrategy Strategy(Map);

		TestEqual(TEXT("Error"), Order(Strategy, 2), FString(TEXT("InvalidArgument: score failed")));
	});
}
