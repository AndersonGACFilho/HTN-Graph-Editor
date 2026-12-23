#pragma once

#include "CoreTypes.h"

/** Why an agent stopped (C# AgentStopReason); the values equal the native core's. */
enum class EHtnAgentStopReason : uint8
{
	/** The goal condition holds. */
	GoalReached,
	/** Planning produced no primitive task. */
	NoPlan,
	/** Actions failed on StallLimit consecutive ticks. */
	Stalled,
};

/** "GoalReached", "NoPlan" or "Stalled" (C# AgentStopReason.ToString()). */
HTNGRAPHCORE_API const TCHAR* LexToString(EHtnAgentStopReason Reason);
