#pragma once

#include "CoreTypes.h"
#include "Misc/Timespan.h"

/** Summary of one FHtnPlanningQueue::ProcessFrame call (C# PlanningQueueFrame). */
struct FHtnPlanningQueueFrame
{
	/** Plans built in the call. */
	int32 PlansBuilt = 0;
	/** Agents still waiting after the call. */
	int32 Deferred = 0;
	/** Time spent in the call, measured with the queue's clock. */
	FTimespan Elapsed;
};
