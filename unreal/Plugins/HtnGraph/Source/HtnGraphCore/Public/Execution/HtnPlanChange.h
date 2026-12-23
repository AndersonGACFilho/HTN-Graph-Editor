#pragma once

#include "Containers/Array.h"
#include "CoreTypes.h"
#include "Execution/HtnExecutablePlan.h"
#include "Execution/HtnPlanViolation.h"
#include "Execution/HtnReplanTrigger.h"
#include "Native/HtnNativeTaskRef.h"
#include "Templates/SharedPointer.h"

/** A plan replacement and why it happened (C# PlanChange). */
struct FHtnPlanChange
{
	/** Tick in which the plan was replaced. */
	int64 TickIndex = 0;
	/** Plan discarded, with its cursor at the moment it was cut (empty when there was none). */
	FHtnExecutablePlan PreviousPlan;
	/** Plan adopted (empty when planning produced no task). */
	FHtnExecutablePlan NewPlan;
	/** Why the plan was replaced. */
	EHtnReplanTrigger Trigger = EHtnReplanTrigger::NoPlan;
	/** Violation behind the trigger, or null. */
	TSharedPtr<const FHtnPlanViolation> Violation;
	/** Roots the planner could not plan. */
	TArray<FHtnNativeTaskRef> UnplannedRoots;
};
