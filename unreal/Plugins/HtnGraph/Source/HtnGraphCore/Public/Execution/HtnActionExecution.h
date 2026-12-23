#pragma once

#include "CoreTypes.h"
#include "Execution/HtnActionExecutionState.h"
#include "Execution/HtnTaskStatus.h"
#include "Misc/Optional.h"
#include "UObject/NameTypes.h"

class FHtnAction;

/** The execution of the current primitive of an agent (C# ActionExecution), a snapshot taken after each tick. */
struct FHtnActionExecution
{
	/** The primitive task being executed (an index of the agent's domain). */
	int32 Task = INDEX_NONE;
	/** The action's stable ID. */
	FName ActionId;
	/** Lifecycle state. */
	EHtnActionExecutionState State = EHtnActionExecutionState::NotStarted;
	/** Status of the last Tick; unset before the first one. */
	TOptional<EHtnTaskStatus> LastStatus;
	/** The pooled instance running the action; valid while the execution is current. */
	FHtnAction* Action = nullptr;
};
