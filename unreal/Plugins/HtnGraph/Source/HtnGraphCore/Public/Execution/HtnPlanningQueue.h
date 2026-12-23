#pragma once

#include "CoreTypes.h"
#include "Events/HtnEvent.h"
#include "Execution/HtnPlanningQueueFrame.h"
#include "HtnError.h"
#include "Templates/Function.h"
#include "Templates/PimplPtr.h"
#include "Templates/SharedPointer.h"

class FHtnAgent;

namespace UE::HtnGraph::Private
{
	struct FExecutionAccess;
}

/**
 * Defers replans beyond a per-frame budget to later frames; one queue per world (C# PlanningQueue), over the native
 * core's queue. Agents that need a plan enqueue once instead of planning; ProcessFrame, called once per frame before
 * the world's agents tick, plans for them in FIFO order from their current blackboards. Agents keep their queue alive
 * (FHtnAgentOptions::PlanningQueue) and leave it when destroyed. Single owner thread.
 */
class HTNGRAPHCORE_API FHtnPlanningQueue
{
public:
	/** Default number of plans built per frame. */
	static constexpr int32 DefaultMaxPlansPerFrame = 4;

	/**
	 * A queue building at most MaxPlansPerFrame plans per frame and stopping once MaxMillisecondsPerFrame of planning
	 * time have passed (0: no time limit; at least one plan is always built), timed by ClockSeconds (seconds; null for
	 * FPlatformTime::Seconds). InvalidArgument with `Max plans per frame must be at least 1, got <value>.` or `Max
	 * milliseconds per frame must be finite and non-negative, got <value>.`.
	 */
	static THtnResult<TSharedRef<FHtnPlanningQueue>> Make(int32 MaxPlansPerFrame = DefaultMaxPlansPerFrame, double MaxMillisecondsPerFrame = 0.0,
	                                                      TFunction<double()> ClockSeconds = nullptr);

	FHtnPlanningQueue(const FHtnPlanningQueue&) = delete;
	FHtnPlanningQueue& operator=(const FHtnPlanningQueue&) = delete;
	~FHtnPlanningQueue();

	/** Agents waiting for a plan. */
	int32 GetPendingCount() const;
	/** Whether Agent is waiting. */
	bool IsQueued(const FHtnAgent& Agent) const;
	/** Plans built per call. */
	int32 GetMaxPlansPerFrame() const;
	/** Time budget per call in milliseconds; 0 for none. */
	double GetMaxMillisecondsPerFrame() const;
	/** Raised after each successful ProcessFrame with what it did. */
	THtnEvent<FHtnPlanningQueueFrame>& OnFrameProcessed();
	/**
	 * Plans for waiting agents in FIFO order within the budget, dropping agents stopped or without authority, and
	 * returns the number built; a planner or validation error of an agent is returned instead (that agent left the
	 * queue and asks again on its next tick; OnFrameProcessed is not raised).
	 */
	THtnResult<int32> ProcessFrame();

private:
	friend struct UE::HtnGraph::Private::FExecutionAccess;
	struct FImpl;

	FHtnPlanningQueue();

	TPimplPtr<FImpl> Impl;
};
