#pragma once

#include "CoreTypes.h"

/** Why the agent built a new plan (C# ReplanTrigger); the values equal the native core's. */
enum class EHtnReplanTrigger : uint8
{
	/** The agent had no plan (first tick or after a stop was cleared). */
	NoPlan,
	/** Every task of the previous plan succeeded. */
	PlanCompleted,
	/** The previous tick's action returned Failure. */
	ActionFailed,
	/** Validation found an InfeasibleTask violation. */
	InfeasibleTask,
	/** Validation found an UnjustifiedMethod violation. */
	UnjustifiedMethod,
	/** RequestReplan or Resume was called. */
	Requested,
	/** SetRootTasks was called. */
	RootTasksChanged,
	/** The agent regained authority and starts without a plan. */
	AuthorityGained,
};

/** The enumerator's name ("NoPlan", "PlanCompleted", ...; C# ReplanTrigger.ToString()). */
HTNGRAPHCORE_API const TCHAR* LexToString(EHtnReplanTrigger Trigger);
