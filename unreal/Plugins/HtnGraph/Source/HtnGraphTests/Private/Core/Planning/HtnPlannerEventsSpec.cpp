#include "Core/Planning/HtnPlanningSpecSupport.h"
#include "Containers/Map.h"
#include "Misc/AutomationTest.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeWorldState.h"
#include "Planning/HtnDeclaredHeuristicStrategy.h"
#include "Planning/HtnMethodScore.h"

namespace UE::HtnGraph::Private::PlannerEventsSpec
{
	using namespace UE::HtnGraph::Private::PlanningTests;

	/** "a, b": names joined. */
	FString Names(const TArray<FName>& Ids)
	{
		TArray<FString> Texts;
		for (const FName Id : Ids)
		{
			Texts.Add(Id.ToString());
		}
		return FString::Join(Texts, TEXT(", "));
	}

	/** The stats of one call of Root, or an empty value when PlanBuilt was not raised. */
	TOptional<FHtnPlanningStats> StatsOf(FPlanDomain& Domain, const FName Root, TSharedRef<IHtnMethodSelectionStrategy> Strategy = MakeShared<FHtnDepthFirstStrategy>(),
	                                     const FHtnPlannerOptions Options = FHtnPlannerOptions())
	{
		TOptional<FHtnPlanningStats> Stats;
		if (!Domain.IsValid())
		{
			return Stats;
		}
		FHtnPlanner Planner = MakePlanner(Domain, MoveTemp(Strategy), Options);
		const FHtnEventSubscription Subscription = Planner.OnPlanBuilt().Subscribe([&Stats](const FHtnPlanningStats& Payload)
		{
			Stats = Payload;
		});
		static_cast<void>(Planner.Plan(Roots(Domain, {Root}), *Domain.State));
		return Stats;
	}

	TOptional<FHtnPlanningStats> CaseNineStats()
	{
		FPlanDomain Domain = FPlanDomain::Gather();
		TMap<FName, FHtnMethodScore> Scores;
		Scores.Add(TEXT("gather.berries"), FHtnMethodScores::Constant(1));
		Scores.Add(TEXT("gather.wood"), FHtnMethodScores::Constant(2));
		Scores.Add(TEXT("gather.stone"), FHtnMethodScores::Constant(1));
		return StatsOf(Domain, TEXT("gather"), MakeShared<FHtnDeclaredHeuristicStrategy>(Scores));
	}

	/** The method IDs PlanDecided carried, or "<not raised>". */
	FString Decided(FPlanDomain& Domain, const TArray<FName>& RootIds)
	{
		if (!Domain.IsValid())
		{
			return Domain.Error;
		}
		FHtnPlanner Planner = MakePlanner(Domain);
		FString Text = TEXT("<not raised>");
		const FHtnEventSubscription Subscription = Planner.OnPlanDecided().Subscribe([&Text, &Domain](const TArray<FHtnMethodDecomposition>& Records)
		{
			TArray<int32> Methods;
			for (const FHtnMethodDecomposition& Record : Records)
			{
				Methods.Add(Record.GetMethod());
			}
			Text = Domain.MethodIds(Methods);
		});
		static_cast<void>(Planner.Plan(Roots(Domain, RootIds), *Domain.State));
		return Text;
	}
} // namespace UE::HtnGraph::Private::PlannerEventsSpec

BEGIN_DEFINE_SPEC(FHtnPlannerEventsSpec, "HtnGraph.Core.PlannerEvents", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnPlannerEventsSpec)

void FHtnPlannerEventsSpec::Define()
{
	using namespace UE::HtnGraph::Private::PlannerEventsSpec;
	using namespace UE::HtnGraph::Private::PlanningTests;

	It(TEXT("Plan_WithPlan_RaisesPlanBuiltOnce"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		if (!Domain.IsValid())
		{
			AddError(Domain.Error);
			return;
		}
		FHtnPlanner Planner = MakePlanner(Domain);
		int32 Count = 0;
		const FHtnEventSubscription Subscription = Planner.OnPlanBuilt().Subscribe([&Count](const FHtnPlanningStats&)
		{
			++Count;
		});
		static_cast<void>(Planner.Plan(Roots(Domain, {TEXT("escape")}), *Domain.State));
		TestEqual(TEXT("Count"), Count, 1);
	});

	It(TEXT("Plan_WithPlan_RaisesPlanDecidedAfterPlanBuilt"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		if (!Domain.IsValid())
		{
			AddError(Domain.Error);
			return;
		}
		FHtnPlanner Planner = MakePlanner(Domain);
		TArray<FString> Order;
		const FHtnEventSubscription Decided = Planner.OnPlanDecided().Subscribe([&Order](const TArray<FHtnMethodDecomposition>&)
		{
			Order.Add(TEXT("decided"));
		});
		const FHtnEventSubscription Built = Planner.OnPlanBuilt().Subscribe([&Order](const FHtnPlanningStats&)
		{
			Order.Add(TEXT("built"));
		});
		static_cast<void>(Planner.Plan(Roots(Domain, {TEXT("escape")}), *Domain.State));
		TestEqual(TEXT("Order"), FString::Join(Order, TEXT(", ")), FString(TEXT("built, decided")));
	});

	It(TEXT("Plan_NoPlan_StillRaisesPlanBuilt"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Blocked();
		TestTrue(TEXT("Raised"), StatsOf(Domain, TEXT("door")).IsSet());
	});

	It(TEXT("Plan_FirstRootFails_PlanDecidedIsEmpty"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Blocked();
		TestEqual(TEXT("Decided"), Decided(Domain, {TEXT("door")}), FString());
	});

	It(TEXT("Plan_SecondRootFails_PlanDecidedCarriesPrefixRecords"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Roots(2);
		TestEqual(TEXT("Decided"), Decided(Domain, {TEXT("r1"), TEXT("r2")}), FString(TEXT("r1.go")));
	});

	It(TEXT("Plan_Backtracking_PlanDecidedOmitsAbandonedRecords"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Gather();
		TestEqual(TEXT("Decided"), Decided(Domain, {TEXT("gather")}), FString(TEXT("gather.berries")));
	});

	It(TEXT("Plan_StrategyFails_RaisesNoPlanBuilt"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Pick(2);
		TestFalse(TEXT("Raised"), StatsOf(Domain, TEXT("pick"), MakeShared<FDropFirstStrategy>()).IsSet());
	});

	It(TEXT("Plan_CaseNineDomain_FeasibleIdsInDeclarationOrder"), [this]()
	{
		const TOptional<FHtnPlanningStats> Stats = CaseNineStats();
		TestEqual(TEXT("Feasible"), Stats.IsSet() ? Names(Stats->FeasibleMethodIds) : FString(), FString(TEXT("gather.water, gather.berries, gather.wood, gather.stone")));
	});

	It(TEXT("Plan_CaseNineDomain_TriedIdsInAttemptOrder"), [this]()
	{
		const TOptional<FHtnPlanningStats> Stats = CaseNineStats();
		TestEqual(TEXT("Tried"), Stats.IsSet() ? Names(Stats->TriedMethodIds) : FString(), FString(TEXT("gather.water, gather.berries")));
	});

	It(TEXT("Plan_CaseNineDomain_CountsOneBacktrack"), [this]()
	{
		const TOptional<FHtnPlanningStats> Stats = CaseNineStats();
		TestEqual(TEXT("Backtracks"), Stats.IsSet() ? Stats->Backtracks : -1, 1);
	});

	It(TEXT("Plan_KeyDoorDomain_MaxDepthIsOne"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		const TOptional<FHtnPlanningStats> Stats = StatsOf(Domain, TEXT("escape"));
		TestEqual(TEXT("MaxDepth"), Stats.IsSet() ? Stats->MaxDepth : -1, 1);
	});

	It(TEXT("Plan_AbandonedBranch_FeasibleIdsIncludeIt"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Make({TEXT("has_bucket")}, [](FHtnNativeDomainBuilder& B)
		{
			FHtnNativeCompoundBuilder Gather = B.Compound(TEXT("gather"), TEXT("gather"));
			Gather.Method(TEXT("gather.water"), TEXT("gather.water")).Call(TEXT("water"));
			Gather.Method(TEXT("gather.berries"), TEXT("gather.berries")).Action(TEXT("pick"), TEXT("pick"));
			FHtnNativePrimitiveBuilder Bucket = B.Compound(TEXT("water"), TEXT("water")).Method(TEXT("water.fetch"), TEXT("water.fetch")).Action(TEXT("use_bucket"), TEXT("use_bucket"));
			FPlanDomain::Is(Bucket, TEXT("has_bucket"), FHtnWorldValue::FromBool(true), TEXT("True"));
		});
		const TOptional<FHtnPlanningStats> Stats = StatsOf(Domain, TEXT("gather"));
		TestEqual(TEXT("Feasible"), Stats.IsSet() ? Names(Stats->FeasibleMethodIds) : Domain.Error, FString(TEXT("gather.water, gather.berries, water.fetch")));
	});

	It(TEXT("Plan_DepthLimitReached_DoesNotCountRejectedCompound"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Loop();
		const TOptional<FHtnPlanningStats> Stats = StatsOf(Domain, TEXT("loop"), MakeShared<FHtnDepthFirstStrategy>(), Depth(3));
		TestEqual(TEXT("MaxDepth"), Stats.IsSet() ? Stats->MaxDepth : -1, 2);
	});

	It(TEXT("Plan_CompoundWithoutFeasibleMethod_CountsItsDepth"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Make({TEXT("open")}, [](FHtnNativeDomainBuilder& B)
		{
			FHtnNativeCompoundBuilder Root = B.Compound(TEXT("root"), TEXT("root"));
			Root.Method(TEXT("root.go"), TEXT("root.go")).Call(TEXT("blocked"));
			Root.Method(TEXT("root.other"), TEXT("root.other")).Action(TEXT("b"), TEXT("b"));
			FHtnNativeMethodBuilder Go = B.Compound(TEXT("blocked"), TEXT("blocked")).Method(TEXT("blocked.go"), TEXT("blocked.go"));
			FPlanDomain::Is(Go, TEXT("open"), FHtnWorldValue::FromBool(true), TEXT("True"));
			Go.Action(TEXT("a"), TEXT("a"));
		});
		const TOptional<FHtnPlanningStats> Stats = StatsOf(Domain, TEXT("root"));
		TestEqual(TEXT("MaxDepth"), Stats.IsSet() ? Stats->MaxDepth : -1, 1);
	});

	It(TEXT("Plan_SubscriberAddedDuringCall_ReceivesNextCallOnly"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		if (!Domain.IsValid())
		{
			AddError(Domain.Error);
			return;
		}
		FHtnPlanner Planner = MakePlanner(Domain);
		int32 Late = 0;
		bool bAdded = false;
		FHtnEventSubscription LateSubscription;
		const FHtnEventSubscription Trace = Planner.OnTraceRecorded().Subscribe([&](const FHtnPlanningTraceEntry&)
		{
			if (!bAdded)
			{
				bAdded = true;
				LateSubscription = Planner.OnPlanBuilt().Subscribe([&Late](const FHtnPlanningStats&)
				{
					++Late;
				});
			}
		});
		static_cast<void>(Planner.Plan(Roots(Domain, {TEXT("escape")}), *Domain.State));
		static_cast<void>(Planner.Plan(Roots(Domain, {TEXT("escape")}), *Domain.State));
		TestEqual(TEXT("Late"), Late, 1);
	});

	It(TEXT("Plan_NoSubscribers_BuildsNoPayload"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		if (!Domain.IsValid())
		{
			AddError(Domain.Error);
			return;
		}
		FHtnPlanner Planner = MakePlanner(Domain);
		static_cast<void>(Planner.Plan(Roots(Domain, {TEXT("escape")}), *Domain.State));
		const int32 Without = Planner.GetBuiltPayloadCount();
		{
			const FHtnEventSubscription Built = Planner.OnPlanBuilt().Subscribe([](const FHtnPlanningStats&)
			{
			});
			const FHtnEventSubscription Trace = Planner.OnTraceRecorded().Subscribe([](const FHtnPlanningTraceEntry&)
			{
			});
			static_cast<void>(Planner.Plan(Roots(Domain, {TEXT("escape")}), *Domain.State));
		}
		const int32 With = Planner.GetBuiltPayloadCount();
		static_cast<void>(Planner.Plan(Roots(Domain, {TEXT("escape")}), *Domain.State));
		TestTrue(TEXT("Payloads"), Without == 0 && With == 13 && Planner.GetBuiltPayloadCount() == 13);
	});
}
