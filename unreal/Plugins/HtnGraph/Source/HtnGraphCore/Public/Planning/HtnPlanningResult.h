#pragma once

#include "Containers/Array.h"
#include "CoreTypes.h"
#include "Native/HtnNativeTaskRef.h"
#include "Native/HtnNativeWorldState.h"
#include "Planning/HtnMethodDecomposition.h"
#include "Templates/SharedPointer.h"

class FHtnNativeDomain;

/** Outcome of one planning call (C# PlanningResult). Move-only: it owns the final state. */
struct HTNGRAPHCORE_API FHtnPlanningResult
{
	FHtnPlanningResult(TSharedRef<const FHtnNativeDomain> InDomain, FHtnNativeWorldState InFinalState)
	    : Domain(MoveTemp(InDomain)), FinalState(MoveTemp(InFinalState))
	{
	}

	/** Keeps the domain alive while the result references its elements. */
	TSharedRef<const FHtnNativeDomain> Domain;
	/** Primitive indices of the planned prefix, in execution order. */
	TArray<int32> Tasks;
	/** One record per method kept, children before their parent. */
	TArray<FHtnMethodDecomposition> Decompositions;
	/** Simulated state after the planned prefix. */
	FHtnNativeWorldState FinalState;
	/** Roots that were planned, in order. */
	TArray<FHtnNativeTaskRef> PlannedRoots;
	/** The first root that could not be planned and every root after it. */
	TArray<FHtnNativeTaskRef> UnplannedRoots;

	/** At least one primitive. */
	bool HasPlan() const { return !Tasks.IsEmpty(); }
};
