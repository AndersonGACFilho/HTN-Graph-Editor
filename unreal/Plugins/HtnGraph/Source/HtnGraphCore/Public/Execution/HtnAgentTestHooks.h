#pragma once

#include "CoreTypes.h"
#include "HtnError.h"
#include "Templates/Function.h"

class FHtnExecutablePlan;
class FHtnNativeWorldState;

/**
 * Test-only seams of an agent (the C# internal validation overload); production code passes none. The native core
 * validates with its own validator, so the seam observes validations instead of replacing them.
 */
struct FHtnAgentTestHooks
{
	/**
	 * Called before each validation the agent runs, with the plan validated and the blackboard; an error fails that
	 * validation and is returned from FHtnAgent::Tick or FHtnPlanningQueue::ProcessFrame. Unset for none.
	 */
	TFunction<FHtnVoidResult(const FHtnExecutablePlan& Plan, const FHtnNativeWorldState& State)> Validate;
};
