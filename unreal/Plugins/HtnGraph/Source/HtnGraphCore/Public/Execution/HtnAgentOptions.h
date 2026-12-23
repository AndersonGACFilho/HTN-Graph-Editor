#pragma once

#include "CoreTypes.h"
#include "Misc/Optional.h"
#include "Templates/SharedPointer.h"

class FHtnPlanningQueue;
class IHtnAuthority;

/** Settings of one agent (C# HtnAgentOptions with immediate full replanning), checked by FHtnAgent::Create. */
struct FHtnAgentOptions
{
	/** Default number of consecutive failing ticks that stall the agent. */
	static constexpr int32 DefaultStallLimit = 5;

	/** Constraint (an id of the planner's domain library) whose holding stops the agent with GoalReached; unset for none. */
	TOptional<int32> Goal;
	/** Consecutive Failure statuses that stop the agent with Stalled; at least 1. */
	int32 StallLimit = DefaultStallLimit;
	/** Validate only after a blackboard change or an ended action (true), or every tick. */
	bool bValidateOnlyWhenChanged = true;
	/** Queue the agent plans through; null plans immediately. */
	TSharedPtr<FHtnPlanningQueue> PlanningQueue;
	/** Authority consulted every tick and by the queue; null behaves as an FHtnLocalAuthority (always true). */
	TSharedPtr<const IHtnAuthority> Authority;
};
