#pragma once

#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Misc/Timespan.h"

/** Planning cost accumulated over several calls (C# PlanningCost). */
struct HTNGRAPHCORE_API FHtnPlanningCost
{
	int32 PlansBuilt = 0;
	FTimespan TotalDuration;
	int32 FeasibleMethods = 0;
	int32 TriedMethods = 0;
	int32 Backtracks = 0;
	int32 MaxDepth = 0;
	int32 Decisions = 0;

	/** max(PlansBuilt - 1, 0). */
	int32 GetReplans() const { return PlansBuilt > 1 ? PlansBuilt - 1 : 0; }

	/**
	 * "Planning: 3 plans (2 replans), 4 of 7 feasible methods tried, 0 backtracks, depth 1, 2 decisions, 0.12 ms",
	 * formatted by the native core (singular nouns for a count of 1, milliseconds rounded half away from zero,
	 * independent of the process locale).
	 */
	FString ToString() const;
};
