#include "Planning/HtnPlanningCostRecorder.h"

#include "Planning/HtnPlanner.h"

FHtnEventSubscriptionSet FHtnPlanningCostRecorder::Attach(FHtnPlanner& Planner)
{
	FHtnEventSubscriptionSet Set;
	Set.Add(Planner.OnPlanBuilt().Subscribe([this](const FHtnPlanningStats& Stats)
	{
		OnPlanBuilt(Stats);
	}));
	Set.Add(Planner.OnPlanDecided().Subscribe([this](const TArray<FHtnMethodDecomposition>& Decompositions)
	{
		OnPlanDecided(Decompositions);
	}));
	return Set;
}

void FHtnPlanningCostRecorder::OnPlanBuilt(const FHtnPlanningStats& Stats)
{
	++Cost.PlansBuilt;
	Cost.TotalDuration += Stats.Duration;
	Cost.FeasibleMethods += Stats.FeasibleMethodIds.Num();
	Cost.TriedMethods += Stats.TriedMethodIds.Num();
	Cost.Backtracks += Stats.Backtracks;
	Cost.MaxDepth = FMath::Max(Cost.MaxDepth, Stats.MaxDepth);
}

void FHtnPlanningCostRecorder::OnPlanDecided(const TConstArrayView<FHtnMethodDecomposition> Decompositions)
{
	for (const FHtnMethodDecomposition& Record : Decompositions)
	{
		if (Record.GetCandidates().Num() > 1)
		{
			++Cost.Decisions;
		}
	}
}

void FHtnPlanningCostRecorder::Reset()
{
	Cost = FHtnPlanningCost();
}
