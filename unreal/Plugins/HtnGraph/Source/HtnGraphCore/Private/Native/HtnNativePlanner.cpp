#include "Native/HtnNativePlanner.h"

#include "Native/HtnNativeAccess.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeErrors.h"
#include "Native/HtnNativeWorldState.h"

#include <span>
#include <vector>

/** The core's planner, its domain, and the records of the last plan in adapter form. */
struct FHtnNativePlanner::FImpl
{
	FImpl(const TSharedRef<const FHtnNativeDomain>& InDomain, const int32 MaxDepth)
	    : Domain(InDomain), Native(UE::HtnGraph::Private::FNativeAccess::Native(*InDomain), MaxDepth) {}

	TSharedRef<const FHtnNativeDomain> Domain;
	htn::Planner Native;
	TArray<FHtnNativeDecomposition> Records;
};

FHtnNativePlanner::FHtnNativePlanner(const TSharedRef<const FHtnNativeDomain>& Domain, const int32 MaxDepth)
{
	checkf(MaxDepth >= MinDepth && MaxDepth <= MaxDepthLimit, TEXT("The depth limit must lie in [%d, %d]; got %d."), MinDepth, MaxDepthLimit, MaxDepth);
	Impl = MakePimpl<FImpl>(Domain, MaxDepth);
}

FHtnNativePlanner::FHtnNativePlanner(FHtnNativePlanner&& Other) = default;
FHtnNativePlanner& FHtnNativePlanner::operator=(FHtnNativePlanner&& Other) = default;
FHtnNativePlanner::~FHtnNativePlanner() = default;

THtnResult<bool> FHtnNativePlanner::Plan(const FHtnNativeWorldState& State, const TConstArrayView<FHtnNativeTaskRef> Roots)
{
	using namespace UE::HtnGraph::Private;
	checkf(Impl.IsValid(), TEXT("The planner was moved from."));
	checkf(&State.GetDomain() == &Impl->Domain.Get(), TEXT("The state belongs to another domain."));
	htn::Planner& Native = Impl->Native;
	if (Native.is_planning())
	{
		// Checked before the root buffer, which the running call still reads.
		return MakeError(FHtnError::Make(EHtnErrorKind::InvalidOperation, FHtnNativeErrors::ReentrantMessage));
	}
	std::vector<htn::TaskRef>& RootBuffer = Native.root_buffer();
	RootBuffer.clear();
	for (const FHtnNativeTaskRef& Root : Roots)
	{
		RootBuffer.push_back(htn::TaskRef{static_cast<htn::TaskKind>(Root.Kind), Root.Index});
	}
	FCallContext Context{&Impl->Domain->GetKeys()};
	const htn::Status Status = Native.plan(FNativeAccess::Native(State), std::span<const htn::TaskRef>(RootBuffer), &Context);
	Impl->Records.Reset();
	for (const htn::Decomposition& Record : Native.records())
	{
		Impl->Records.Add({Record.method, Record.compound, Record.start, Record.end, Record.depth});
	}
	if (Status != htn::Status::Ok && Status != htn::Status::NoPlan)
	{
		return MakeError(ToHtnError(Native.last_error(), &FNativeAccess::Native(*Impl->Domain), &Impl->Domain->GetKeys()));
	}
	return MakeValue(Status == htn::Status::Ok);
}

TConstArrayView<int32> FHtnNativePlanner::GetTasks() const
{
	checkf(Impl.IsValid(), TEXT("The planner was moved from."));
	const std::vector<int32_t>& Tasks = Impl->Native.tasks();
	return TConstArrayView<int32>(Tasks.data(), static_cast<int32>(Tasks.size()));
}

TConstArrayView<FHtnNativeDecomposition> FHtnNativePlanner::GetRecords() const
{
	checkf(Impl.IsValid(), TEXT("The planner was moved from."));
	return Impl->Records;
}

int32 FHtnNativePlanner::GetPlannedRoots() const
{
	checkf(Impl.IsValid(), TEXT("The planner was moved from."));
	return Impl->Native.planned_roots();
}

int32 FHtnNativePlanner::GetMaxDepth() const
{
	checkf(Impl.IsValid(), TEXT("The planner was moved from."));
	return Impl->Native.max_depth();
}
