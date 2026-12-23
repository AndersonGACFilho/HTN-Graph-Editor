#include "Planning/HtnPlanningCost.h"

#include "Native/HtnNativeAccess.h"

FString FHtnPlanningCost::ToString() const
{
	using namespace UE::HtnGraph::Private;
	htn::PlanningCost Native;
	Native.plans_built = PlansBuilt;
	Native.total_duration_ticks = TotalDuration.GetTicks();
	Native.feasible_methods = FeasibleMethods;
	Native.tried_methods = TriedMethods;
	Native.backtracks = Backtracks;
	Native.max_depth = MaxDepth;
	Native.decisions = Decisions;
	return FromUtf8(Native.to_string());
}
