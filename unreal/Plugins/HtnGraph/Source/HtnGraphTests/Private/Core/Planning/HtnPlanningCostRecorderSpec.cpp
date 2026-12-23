#include "Core/Planning/HtnPlanningSpecSupport.h"
#include "Internationalization/Culture.h"
#include "Internationalization/Internationalization.h"
#include "Misc/AutomationTest.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeWorldState.h"
#include "Planning/HtnPlanningCostRecorder.h"

namespace UE::HtnGraph::Private::PlanningCostRecorderSpec
{
	using namespace UE::HtnGraph::Private::PlanningTests;

	FHtnPlanningStats Stats(const int32 Feasible, const int32 Tried, const int32 Backtracks, const int32 MaxDepth)
	{
		FHtnPlanningStats Result;
		Result.FeasibleMethodIds.Init(NAME_None, Feasible);
		Result.TriedMethodIds.Init(NAME_None, Tried);
		Result.Backtracks = Backtracks;
		Result.MaxDepth = MaxDepth;
		return Result;
	}

	FHtnPlanningCost Cost(const int32 PlansBuilt, const int64 Ticks, const int32 Feasible, const int32 Tried, const int32 Backtracks, const int32 MaxDepth, const int32 Decisions)
	{
		FHtnPlanningCost Result;
		Result.PlansBuilt = PlansBuilt;
		Result.TotalDuration = FTimespan(Ticks);
		Result.FeasibleMethods = Feasible;
		Result.TriedMethods = Tried;
		Result.Backtracks = Backtracks;
		Result.MaxDepth = MaxDepth;
		Result.Decisions = Decisions;
		return Result;
	}

	void PlanKeyDoor(FHtnPlanner& Planner, const FPlanDomain& Domain)
	{
		static_cast<void>(Planner.Plan(Roots(Domain, {TEXT("escape")}), *Domain.State));
	}
} // namespace UE::HtnGraph::Private::PlanningCostRecorderSpec

BEGIN_DEFINE_SPEC(FHtnPlanningCostRecorderSpec, "HtnGraph.Core.PlanningCostRecorder", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnPlanningCostRecorderSpec)

void FHtnPlanningCostRecorderSpec::Define()
{
	using namespace UE::HtnGraph::Private::PlanningCostRecorderSpec;
	using namespace UE::HtnGraph::Private::PlanningTests;

	It(TEXT("Snapshot_NoPlans_ReturnsZeros"), [this]()
	{
		const FHtnPlanningCost Value = FHtnPlanningCostRecorder().Snapshot();
		TestTrue(TEXT("Zeros"), Value.PlansBuilt == 0 && Value.GetReplans() == 0 && Value.FeasibleMethods == 0 && Value.TriedMethods == 0 && Value.Backtracks == 0 &&
		                            Value.MaxDepth == 0 && Value.Decisions == 0 && Value.TotalDuration.GetTicks() == 0);
	});

	It(TEXT("Snapshot_ThreePlans_ReplansIsTwo"), [this]()
	{
		FHtnPlanningCostRecorder Recorder;
		for (int32 Index = 0; Index < 3; ++Index)
		{
			Recorder.OnPlanBuilt(Stats(1, 1, 0, 0));
		}
		TestEqual(TEXT("Replans"), Recorder.Snapshot().GetReplans(), 2);
	});

	It(TEXT("Snapshot_TwoStats_SumsFeasibleAndTried"), [this]()
	{
		FHtnPlanningCostRecorder Recorder;
		Recorder.OnPlanBuilt(Stats(3, 1, 0, 0));
		Recorder.OnPlanBuilt(Stats(2, 2, 1, 0));
		TestTrue(TEXT("Sums"), Recorder.Snapshot().FeasibleMethods == 5 && Recorder.Snapshot().TriedMethods == 3);
	});

	It(TEXT("Snapshot_TwoStats_TakesMaximumDepth"), [this]()
	{
		FHtnPlanningCostRecorder Recorder;
		Recorder.OnPlanBuilt(Stats(1, 1, 0, 3));
		Recorder.OnPlanBuilt(Stats(1, 1, 0, 1));
		TestEqual(TEXT("MaxDepth"), Recorder.Snapshot().MaxDepth, 3);
	});

	It(TEXT("OnPlanDecided_SingleCandidate_IsNotADecision"), [this]()
	{
		FHtnPlanningCostRecorder Recorder;
		const TArray<FHtnMethodDecomposition> Records = {FHtnMethodDecomposition(0, 0, 0, 0, 0, {0}, 0)};
		Recorder.OnPlanDecided(Records);
		TestEqual(TEXT("Decisions"), Recorder.Snapshot().Decisions, 0);
	});

	It(TEXT("OnPlanDecided_TwoCandidates_IsADecision"), [this]()
	{
		FHtnPlanningCostRecorder Recorder;
		const TArray<FHtnMethodDecomposition> Records = {FHtnMethodDecomposition(0, 0, 0, 0, 0, {0, 1}, 0)};
		Recorder.OnPlanDecided(Records);
		TestEqual(TEXT("Decisions"), Recorder.Snapshot().Decisions, 1);
	});

	It(TEXT("Attach_ResetHandle_StopsRecording"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		if (!Domain.IsValid())
		{
			AddError(Domain.Error);
			return;
		}
		FHtnPlanner Planner = MakePlanner(Domain);
		FHtnPlanningCostRecorder Recorder;
		Recorder.Attach(Planner).Reset();
		PlanKeyDoor(Planner, Domain);
		TestEqual(TEXT("PlansBuilt"), Recorder.Snapshot().PlansBuilt, 0);
	});

	It(TEXT("Attach_TwoPlanners_SumsBoth"), [this]()
	{
		FPlanDomain First = FPlanDomain::KeyDoor();
		FPlanDomain Second = FPlanDomain::KeyDoor();
		if (!First.IsValid() || !Second.IsValid())
		{
			AddError(First.Error + Second.Error);
			return;
		}
		FHtnPlanner FirstPlanner = MakePlanner(First);
		FHtnPlanner SecondPlanner = MakePlanner(Second);
		FHtnPlanningCostRecorder Recorder;
		const FHtnEventSubscriptionSet A = Recorder.Attach(FirstPlanner);
		const FHtnEventSubscriptionSet B = Recorder.Attach(SecondPlanner);
		PlanKeyDoor(FirstPlanner, First);
		PlanKeyDoor(SecondPlanner, Second);
		const FHtnPlanningCost Value = Recorder.Snapshot();
		TestTrue(TEXT("Both"), Value.PlansBuilt == 2 && Value.FeasibleMethods == 6 && Value.TriedMethods == 6 && Value.MaxDepth == 1 && Value.Decisions == 0);
	});

	It(TEXT("Reset_AfterPlans_ReturnsZeros"), [this]()
	{
		FHtnPlanningCostRecorder Recorder;
		Recorder.OnPlanBuilt(Stats(1, 1, 0, 0));
		Recorder.Reset();
		TestEqual(TEXT("PlansBuilt"), Recorder.Snapshot().PlansBuilt, 0);
	});

	It(TEXT("ToString_OnePlan_UsesSingularNouns"), [this]()
	{
		TestEqual(TEXT("Text"), Cost(1, 500, 1, 1, 1, 0, 1).ToString(),
		          FString(TEXT("Planning: 1 plan (0 replans), 1 of 1 feasible method tried, 1 backtrack, depth 0, 1 decision, 0.05 ms")));
	});

	It(TEXT("ToString_ThreePlans_UsesPluralNouns"), [this]()
	{
		TestEqual(TEXT("Text"), Cost(3, 1200, 7, 4, 0, 1, 2).ToString(),
		          FString(TEXT("Planning: 3 plans (2 replans), 4 of 7 feasible methods tried, 0 backtracks, depth 1, 2 decisions, 0.12 ms")));
	});

	It(TEXT("ToString_UnderPortugueseLocale_UsesDot"), [this]()
	{
		FInternationalization& I18n = FInternationalization::Get();
		const FString Previous = I18n.GetCurrentCulture()->GetName();
		I18n.SetCurrentCulture(TEXT("pt-BR"));
		const FString Portuguese = Cost(3, 1200, 7, 4, 0, 1, 2).ToString();
		I18n.SetCurrentCulture(TEXT("en-US"));
		const FString English = Cost(3, 1200, 7, 4, 0, 1, 2).ToString();
		I18n.SetCurrentCulture(Previous);
		TestTrue(TEXT("Same text"), Portuguese == English && Portuguese.EndsWith(TEXT("0.12 ms")));
	});
}
