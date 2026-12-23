#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "CoreTypes.h"
#include "Events/HtnEvent.h"
#include "HtnError.h"
#include "Native/HtnNativeTaskRef.h"
#include "Planning/HtnMethodDecomposition.h"
#include "Planning/HtnMethodSelectionStrategy.h"
#include "Planning/HtnPlannerOptions.h"
#include "Planning/HtnPlanningResult.h"
#include "Planning/HtnPlanningStats.h"
#include "Planning/HtnPlanningTraceEntry.h"
#include "Templates/PimplPtr.h"
#include "Templates/SharedPointer.h"

class FHtnNativeDomain;
class FHtnNativeWorldState;

namespace UE::HtnGraph::Private
{
	struct FNativeAccess;
}

/**
 * Builds plans by recursive HTN decomposition with method-level backtracking (C# Planner), over the native
 * core's planner. Not reentrant (checkf); different planners may plan concurrently on different threads
 * over one domain. A planner belongs to one agent; a stateful strategy belongs to one planner.
 */
class HTNGRAPHCORE_API FHtnPlanner
{
public:
	FHtnPlanner(TSharedRef<const FHtnNativeDomain> Domain, TSharedRef<IHtnMethodSelectionStrategy> Strategy,
	            FHtnPlannerOptions Options = FHtnPlannerOptions());
	FHtnPlanner(const FHtnPlanner&) = delete;
	FHtnPlanner& operator=(const FHtnPlanner&) = delete;
	~FHtnPlanner();

	const TSharedRef<const FHtnNativeDomain>& GetDomain() const;
	IHtnMethodSelectionStrategy& GetStrategy() const;
	const FHtnPlannerOptions& GetOptions() const;

	/**
	 * Plans the roots in order from a private copy of State (a state of the planner's domain), which is never
	 * written. Returns the first error met (a condition, effect, free logic or strategy error, MethodOrdering,
	 * or UnknownTaskType for a null root) and then raises neither OnPlanBuilt nor OnPlanDecided.
	 */
	THtnResult<FHtnPlanningResult> Plan(TConstArrayView<FHtnNativeTaskRef> RootTasks, const FHtnNativeWorldState& State);

	/** Raised once per successful Plan call with its cost. */
	THtnEvent<FHtnPlanningStats>& OnPlanBuilt();
	/** Raised once per successful Plan call, after OnPlanBuilt, with the returned records (the result's own array). */
	THtnEvent<TArray<FHtnMethodDecomposition>>& OnPlanDecided();
	/** Raised for each step of the search while Plan runs. */
	THtnEvent<FHtnPlanningTraceEntry>& OnTraceRecorded();

	/** Number of event payloads (stats and trace entries) this planner built; diagnostics for the specs. */
	int32 GetBuiltPayloadCount() const;

private:
	friend struct UE::HtnGraph::Private::FNativeAccess;
	struct FImpl;

	TPimplPtr<FImpl> Impl;
};
