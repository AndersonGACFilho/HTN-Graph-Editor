#include "Core/Planning/HtnPlanningSpecSupport.h"
#include "Misc/AutomationTest.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeWorldState.h"

namespace UE::HtnGraph::Private::PlanningTraceSpec
{
	using namespace UE::HtnGraph::Private::PlanningTests;

	const TCHAR* KindName(const EHtnPlanningTraceKind Kind)
	{
		switch (Kind)
		{
		case EHtnPlanningTraceKind::RootStarted:
			return TEXT("RootStarted");
		case EHtnPlanningTraceKind::CompoundExpanded:
			return TEXT("CompoundExpanded");
		case EHtnPlanningTraceKind::MethodApplied:
			return TEXT("MethodApplied");
		case EHtnPlanningTraceKind::MethodFailed:
			return TEXT("MethodFailed");
		case EHtnPlanningTraceKind::PrimitivePlanned:
			return TEXT("PrimitivePlanned");
		case EHtnPlanningTraceKind::PrimitiveRejected:
			return TEXT("PrimitiveRejected");
		case EHtnPlanningTraceKind::DepthLimitReached:
			return TEXT("DepthLimitReached");
		case EHtnPlanningTraceKind::RootUnplanned:
			return TEXT("RootUnplanned");
		}
		return TEXT("?");
	}

	/** The entries of one call of RootIds. */
	TArray<FHtnPlanningTraceEntry> Trace(FPlanDomain& Domain, const TArray<FName>& RootIds, const FHtnPlannerOptions Options = FHtnPlannerOptions())
	{
		TArray<FHtnPlanningTraceEntry> Entries;
		if (!Domain.IsValid())
		{
			return Entries;
		}
		FHtnPlanner Planner = MakePlanner(Domain, MakeShared<FHtnDepthFirstStrategy>(), Options);
		const FHtnEventSubscription Subscription = Planner.OnTraceRecorded().Subscribe([&Entries](const FHtnPlanningTraceEntry& Entry)
		{
			Entries.Add(Entry);
		});
		static_cast<void>(Planner.Plan(Roots(Domain, RootIds), *Domain.State));
		return Entries;
	}

	int32 Count(const TArray<FHtnPlanningTraceEntry>& Entries, const EHtnPlanningTraceKind Kind)
	{
		return Entries.FilterByPredicate([Kind](const FHtnPlanningTraceEntry& Entry)
		{
			return Entry.Kind == Kind;
		}).Num();
	}
} // namespace UE::HtnGraph::Private::PlanningTraceSpec

BEGIN_DEFINE_SPEC(FHtnPlanningTraceSpec, "HtnGraph.Core.PlanningTrace", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnPlanningTraceSpec)

void FHtnPlanningTraceSpec::Define()
{
	using namespace UE::HtnGraph::Private::PlanningTraceSpec;
	using namespace UE::HtnGraph::Private::PlanningTests;

	It(TEXT("Plan_KeyDoorDomain_FirstEntryIsRootStarted"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		const TArray<FHtnPlanningTraceEntry> Entries = Trace(Domain, {TEXT("escape")});
		TestTrue(TEXT("First"), !Entries.IsEmpty() && Entries[0].Kind == EHtnPlanningTraceKind::RootStarted);
	});

	It(TEXT("Plan_KeyDoorDomain_TraceKindsInSearchOrder"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		TArray<FString> Kinds;
		for (const FHtnPlanningTraceEntry& Entry : Trace(Domain, {TEXT("escape")}))
		{
			Kinds.Add(FString::Printf(TEXT("%s %s"), KindName(Entry.Kind), *Domain.TaskId(Entry.Task)));
		}
		TestEqual(TEXT("Kinds"), FString::Join(Kinds, TEXT(" | ")),
		          FString(TEXT("RootStarted escape | CompoundExpanded escape | CompoundExpanded ensure_has_key | PrimitivePlanned go_to_key | PrimitivePlanned pickup_key | "
		                       "MethodApplied ensure_has_key | CompoundExpanded ensure_door_open | PrimitivePlanned go_to_door | PrimitivePlanned open_door | "
		                       "MethodApplied ensure_door_open | PrimitivePlanned go_to_goal | MethodApplied escape")));
	});

	It(TEXT("Plan_InfeasibleMethod_ExpandedEntryListsFailedConditions"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		FString Text;
		for (const FHtnPlanningTraceEntry& Entry : Trace(Domain, {TEXT("escape")}))
		{
			if (Entry.Kind == EHtnPlanningTraceKind::CompoundExpanded && Domain.TaskId(Entry.Task) == TEXT("ensure_has_key") && Entry.InfeasibleMethods.Num() == 1)
			{
				const FHtnInfeasibleMethod& Infeasible = Entry.InfeasibleMethods[0];
				Text = Domain.MethodIds({Infeasible.Method}) + TEXT(": ") + (Infeasible.FailedConditions.Num() == 1 ? Infeasible.FailedConditions[0].Key.ToString() : FString());
			}
		}
		TestEqual(TEXT("Infeasible"), Text, FString(TEXT("ensure_has_key.already_has_key: has_key")));
	});

	It(TEXT("Plan_RejectedPrimitive_EntryListsFailedPreconditions"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Blocked();
		const TArray<FHtnPlanningTraceEntry> Entries = Trace(Domain, {TEXT("door")});
		const FHtnPlanningTraceEntry* Rejected = Entries.FindByPredicate([](const FHtnPlanningTraceEntry& Entry)
		{
			return Entry.Kind == EHtnPlanningTraceKind::PrimitiveRejected;
		});
		TestTrue(TEXT("Failed"), Rejected != nullptr && Rejected->FailedConditions.Num() == 1 && Rejected->FailedConditions[0].Key == FName(TEXT("open")) &&
		                             Rejected->FailedConditions[0].Text.StartsWith(TEXT("open is True: ")) &&
		                             Rejected->FailedConditions[0].Text.EndsWith(TEXT("(missing)")));
	});

	It(TEXT("Plan_FailedMethod_RaisesMethodFailed"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Blocked();
		const TArray<FHtnPlanningTraceEntry> Entries = Trace(Domain, {TEXT("door")});
		const FHtnPlanningTraceEntry* Failed = Entries.FindByPredicate([](const FHtnPlanningTraceEntry& Entry)
		{
			return Entry.Kind == EHtnPlanningTraceKind::MethodFailed;
		});
		TestEqual(TEXT("Method"), Failed != nullptr ? Domain.MethodIds({Failed->Method}) : FString(), FString(TEXT("door.push")));
	});

	It(TEXT("Plan_AppliedMethod_EntryCarriesSpan"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		const TArray<FHtnPlanningTraceEntry> Entries = Trace(Domain, {TEXT("escape")});
		TestTrue(TEXT("Span"), !Entries.IsEmpty() && Entries.Last().Kind == EHtnPlanningTraceKind::MethodApplied && Entries.Last().StartIndex == 0 && Entries.Last().EndIndex == 5);
	});

	It(TEXT("Plan_DepthLimit_RaisesDepthLimitReached"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Loop();
		TestEqual(TEXT("Count"), Count(Trace(Domain, {TEXT("loop")}, Depth(2)), EHtnPlanningTraceKind::DepthLimitReached), 1);
	});

	It(TEXT("Plan_RootFails_RaisesRootUnplannedOnce"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Blocked();
		TestEqual(TEXT("Count"), Count(Trace(Domain, {TEXT("door"), TEXT("door")}), EHtnPlanningTraceKind::RootUnplanned), 1);
	});
}
