#include "Execution/HtnExecutablePlan.h"

#include "Native/HtnNativeAccess.h"
#include "Native/HtnNativeDomain.h"
#include "Planning/HtnPlanningResult.h"

#include <utility>
#include <vector>

namespace UE::HtnGraph::Private::ExecutablePlan
{
	/** The core plan of Tasks and Decompositions (their candidates flattened into one pool, in order). */
	htn::Status MakeNative(const htn::Domain& Domain, const TArray<int32>& Tasks, const TArray<FHtnMethodDecomposition>& Decompositions,
	                       htn::ExecutablePlan& Out, htn::ErrorInfo& Error)
	{
		std::vector<htn::Decomposition> Records;
		Records.reserve(static_cast<std::size_t>(Decompositions.Num()));
		std::vector<int32_t> Pool;
		for (const FHtnMethodDecomposition& Record : Decompositions)
		{
			const int32 Start = static_cast<int32>(Pool.size());
			Pool.insert(Pool.end(), Record.GetCandidates().begin(), Record.GetCandidates().end());
			Records.push_back(htn::Decomposition{Record.GetMethod(), Record.GetCompoundTask(), Record.GetStartIndex(), Record.GetEndIndex(), Record.GetDepth(), Start,
			                                     Record.GetCandidates().Num(), Record.GetFailed().Num()});
		}
		return htn::ExecutablePlan::make(Domain, std::vector<int32_t>(Tasks.GetData(), Tasks.GetData() + Tasks.Num()), std::move(Records), std::move(Pool), Out,
		                                 Error);
	}

	TConstArrayView<int32> View(const std::span<const int32_t> Items)
	{
		return TConstArrayView<int32>(Items.data(), static_cast<int32>(Items.size()));
	}
} // namespace UE::HtnGraph::Private::ExecutablePlan

FHtnExecutablePlan::FHtnExecutablePlan() = default;

FHtnExecutablePlan::FHtnExecutablePlan(TSharedPtr<const FHtnNativeDomain> InDomain, TSharedPtr<const FState> InState)
    : Domain(MoveTemp(InDomain)), State(MoveTemp(InState))
{
}

THtnResult<FHtnExecutablePlan> FHtnExecutablePlan::Make(TSharedRef<const FHtnNativeDomain> InDomain, TArray<int32> Tasks,
                                                        TArray<FHtnMethodDecomposition> Decompositions)
{
	using namespace UE::HtnGraph::Private;
	const htn::Domain& Native = FNativeAccess::Native(*InDomain);
	TSharedRef<FState> Made = MakeShared<FState>();
	htn::ErrorInfo Error;
	if (ExecutablePlan::MakeNative(Native, Tasks, Decompositions, Made->Native, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, &Native, &InDomain->GetKeys()));
	}
	Made->Decompositions = MakeShared<const TArray<FHtnMethodDecomposition>>(MoveTemp(Decompositions));
	return MakeValue(FHtnExecutablePlan(MoveTemp(InDomain), MoveTemp(Made)));
}

FHtnExecutablePlan FHtnExecutablePlan::FromResult(FHtnPlanningResult&& Result)
{
	THtnResult<FHtnExecutablePlan> Plan = Make(Result.Domain, MoveTemp(Result.Tasks), MoveTemp(Result.Decompositions));
	checkf(Plan.HasValue(), TEXT("A planning result always makes a valid plan: %s"), *Plan.GetError().ToString());
	return Plan.StealValue();
}

TConstArrayView<int32> FHtnExecutablePlan::GetTasks() const
{
	return State.IsValid() ? UE::HtnGraph::Private::ExecutablePlan::View(State->Native.tasks()) : TConstArrayView<int32>();
}

TConstArrayView<FHtnMethodDecomposition> FHtnExecutablePlan::GetDecompositions() const
{
	return State.IsValid() ? TConstArrayView<FHtnMethodDecomposition>(*State->Decompositions) : TConstArrayView<FHtnMethodDecomposition>();
}

int32 FHtnExecutablePlan::GetExecutedCount() const
{
	return State.IsValid() ? State->Native.executed_count() : 0;
}

bool FHtnExecutablePlan::IsCurrentStarted() const
{
	return State.IsValid() && State->Native.current_started();
}

bool FHtnExecutablePlan::IsComplete() const
{
	return !State.IsValid() || State->Native.is_complete();
}

int32 FHtnExecutablePlan::GetCurrent() const
{
	return State.IsValid() ? State->Native.current() : INDEX_NONE;
}

TConstArrayView<int32> FHtnExecutablePlan::GetRemainingTasks() const
{
	return State.IsValid() ? UE::HtnGraph::Private::ExecutablePlan::View(State->Native.remaining_tasks()) : TConstArrayView<int32>();
}

TArray<FHtnMethodDecomposition> FHtnExecutablePlan::GetRemainingDecompositions() const
{
	TArray<FHtnMethodDecomposition> Remaining;
	if (!State.IsValid())
	{
		return Remaining;
	}
	std::vector<htn::RemainingDecomposition> Records;
	State->Native.remaining_records(Records);
	Remaining.Reserve(static_cast<int32>(Records.size()));
	for (const htn::RemainingDecomposition& Record : Records)
	{
		const FHtnMethodDecomposition& Source = (*State->Decompositions)[Record.record];
		Remaining.Add(Source.Rebased(Record.start, Record.end, Record.opened));
	}
	return Remaining;
}

FHtnExecutablePlan FHtnExecutablePlan::Advance() const
{
	checkf(!IsComplete(), TEXT("The plan has no current task."));
	TSharedRef<FState> Next = MakeShared<FState>();
	htn::ErrorInfo Error;
	static_cast<void>(State->Native.advance(Next->Native, Error));
	Next->Decompositions = State->Decompositions;
	return FHtnExecutablePlan(Domain, MoveTemp(Next));
}

FHtnExecutablePlan FHtnExecutablePlan::StartCurrent() const
{
	checkf(!IsComplete(), TEXT("The plan has no current task."));
	TSharedRef<FState> Started = MakeShared<FState>();
	htn::ErrorInfo Error;
	static_cast<void>(State->Native.start_current(Started->Native, Error));
	Started->Decompositions = State->Decompositions;
	return FHtnExecutablePlan(Domain, MoveTemp(Started));
}

bool FHtnExecutablePlan::IsOpened(const FHtnMethodDecomposition& Decomposition) const
{
	return State.IsValid() ? State->Native.is_opened(Decomposition.GetStartIndex(), Decomposition.GetEndIndex()) : Decomposition.GetStartIndex() < 0;
}

namespace UE::HtnGraph::Private
{
	FHtnExecutablePlan FNativeAccess::MakePlan(const TSharedRef<const FHtnNativeDomain>& Domain, const htn::ExecutablePlan& Plan,
	                                           TSharedPtr<const TArray<FHtnMethodDecomposition>> Records)
	{
		TSharedRef<FHtnExecutablePlan::FState> Made = MakeShared<FHtnExecutablePlan::FState>();
		Made->Native = Plan;
		Made->Decompositions = MoveTemp(Records);
		return FHtnExecutablePlan(Domain, MoveTemp(Made));
	}
} // namespace UE::HtnGraph::Private
