#pragma once

#include "Containers/ArrayView.h"
#include "CoreTypes.h"
#include "Events/HtnEventSubscriptionSet.h"
#include "Planning/HtnMethodDecomposition.h"
#include "Planning/HtnPlanningCost.h"
#include "Planning/HtnPlanningStats.h"

class FHtnPlanner;

/** Sums the cost of the plans built by the planners it is attached to (C# PlanningCostRecorder). Single owner. */
class HTNGRAPHCORE_API FHtnPlanningCostRecorder
{
public:
	/** Subscribes to OnPlanBuilt and OnPlanDecided; resetting the returned set unsubscribes. The recorder must outlive it. */
	[[nodiscard]] FHtnEventSubscriptionSet Attach(FHtnPlanner& Planner);
	/** Records the cost of one call. */
	void OnPlanBuilt(const FHtnPlanningStats& Stats);
	/** Counts the decisions kept in one plan: the records with more than one candidate. */
	void OnPlanDecided(TConstArrayView<FHtnMethodDecomposition> Decompositions);
	/** Forgets everything recorded. */
	void Reset();
	/** The cost summed so far (does not reset). */
	FHtnPlanningCost Snapshot() const { return Cost; }

private:
	FHtnPlanningCost Cost;
};
