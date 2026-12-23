#pragma once

#include "Containers/ArrayView.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Execution/HtnAgentStopReason.h"
#include "Execution/HtnExecutablePlan.h"
#include "Execution/HtnPlanViolation.h"
#include "Execution/HtnReplanTrigger.h"
#include "Execution/HtnTaskStatus.h"
#include "Misc/Optional.h"
#include "Templates/SharedPointer.h"

/** Result of one agent tick (C# AgentTickResult). Tasks are primitive indices of the agent's domain. */
struct FHtnAgentTickResult
{
	/** Number of the tick, starting at 1. */
	int64 TickIndex = 0;
	/** Primitive executed in this tick, or INDEX_NONE. */
	int32 Task = INDEX_NONE;
	/** Status the action returned; unset when no action ran. */
	TOptional<EHtnTaskStatus> Status;
	/** Whether a new plan was adopted in this tick. */
	bool bReplanned = false;
	/** Why, when bReplanned. */
	TOptional<EHtnReplanTrigger> ReplanTrigger;
	/** Plan after the tick (shares the agent's arrays); empty after a Failure. */
	FHtnExecutablePlan PlanAfterTick;
	/** Plan adopted in this tick; empty unless bReplanned. */
	FHtnExecutablePlan NewPlan;
	/** Violation that triggered the replan, or null. */
	TSharedPtr<const FHtnPlanViolation> Violation;
	/** Primitive whose running action was aborted in this tick, or INDEX_NONE. */
	int32 AbortedTask = INDEX_NONE;
	/** Set when the agent stopped in this tick or was already stopped. */
	TOptional<EHtnAgentStopReason> StopReason;
	/** `Goal reached.`, `No valid plan.` or `Stalled after <n> failing ticks.` when stopped; empty otherwise. */
	FString Message;
	/** True when the tick needed a plan and is waiting for the planning queue. */
	bool bWaitingForPlanning = false;
	/** True when the tick did nothing because the instance lacks authority. */
	bool bSkippedWithoutAuthority = false;

	/** Tasks of NewPlan when bReplanned, else an empty view (C# PlannedTasks). */
	TConstArrayView<int32> GetPlannedTasks() const { return bReplanned ? NewPlan.GetTasks() : TConstArrayView<int32>(); }
	/** Tasks still pending after this tick (C# RemainingPlan). */
	TConstArrayView<int32> GetRemainingPlan() const { return PlanAfterTick.GetRemainingTasks(); }
};
