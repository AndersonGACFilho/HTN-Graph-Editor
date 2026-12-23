#pragma once

#include "Containers/Array.h"
#include "CoreTypes.h"
#include "Misc/Timespan.h"
#include "UObject/NameTypes.h"

/** Cost of one Plan call (C# PlanningStats; counters identical to the spec). */
struct FHtnPlanningStats
{
	/** Wall-clock time from the start of Plan to just before OnPlanBuilt, in 100 ns ticks. */
	FTimespan Duration;
	/** IDs of the feasible methods of every expanded compound task, failed branches included, in expansion order. */
	TArray<FName> FeasibleMethodIds;
	/** IDs of the methods the planner attempted, in attempt order. */
	TArray<FName> TriedMethodIds;
	/** Attempted methods whose decomposition failed. */
	int32 Backtracks = 0;
	/** Deepest compound task expanded; 0 when only roots or nothing were expanded. */
	int32 MaxDepth = 0;
};
