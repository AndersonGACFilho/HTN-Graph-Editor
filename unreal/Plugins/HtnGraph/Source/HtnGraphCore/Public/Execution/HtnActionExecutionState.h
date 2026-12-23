#pragma once

#include "CoreTypes.h"

/** Lifecycle state of one action execution (C# ActionExecutionState); the values equal the native core's. */
enum class EHtnActionExecutionState : uint8
{
	/** Not ticked yet. */
	NotStarted,
	/** Started; the last tick returned Running. */
	Running,
	/** A tick returned Success or Failure and OnEnd was called. */
	Ended,
	/** Interrupted while running; OnAbort was called. */
	Aborted,
};
