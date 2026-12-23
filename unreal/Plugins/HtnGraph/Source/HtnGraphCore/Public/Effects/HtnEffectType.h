#pragma once

#include "CoreTypes.h"

/** When an effect set applies; values equal the native core's and C# EffectType. */
enum class EHtnEffectType : uint8
{
	/** Only to the planner's simulated state. */
	PlanOnly,
	/** To the simulated state and, when the action succeeds, to the agent's blackboard. */
	PlanAndExecute
};
