#pragma once

#include "Containers/ArrayView.h"
#include "CoreTypes.h"
#include "Execution/HtnPlanValidation.h"
#include "HtnError.h"
#include "Planning/HtnMethodDecomposition.h"

class FHtnExecutablePlan;
class FHtnNativeWorldState;

/**
 * Validates the remaining plan and the decomposition that produced it (C# PlanValidator), over the native core's
 * validator. Stateless: one validator may serve every agent and thread.
 */
class HTNGRAPHCORE_API FHtnPlanValidator
{
public:
	/**
	 * Validates RemainingTasks (primitive indices of State's domain) and RemainingDecompositions (rebased on them,
	 * with opened flags) from a copy of State, which is never written. InvalidArgument when a record spans beyond
	 * RemainingTasks (`Decomposition of method '<id>' spans [<start>,<end>) outside a remaining plan of <count>
	 * tasks.`) or an index is outside the domain; condition, effect and free-logic errors propagate.
	 */
	THtnResult<FHtnPlanValidation> Validate(TConstArrayView<int32> RemainingTasks, TConstArrayView<FHtnMethodDecomposition> RemainingDecompositions,
	                                        const FHtnNativeWorldState& State) const;
	/** Validates the remaining tasks and records of Plan (a plan of State's domain, checkf otherwise); the empty plan is valid. */
	THtnResult<FHtnPlanValidation> Validate(const FHtnExecutablePlan& Plan, const FHtnNativeWorldState& State) const;
};
