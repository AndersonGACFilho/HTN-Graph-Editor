#pragma once

#include "CoreTypes.h"
#include "Execution/HtnPlanViolation.h"
#include "Templates/SharedPointer.h"

/** Outcome of validating a remaining plan (C# PlanValidation); shared so tick results can hold it cheaply. */
struct HTNGRAPHCORE_API FHtnPlanValidation
{
	/** Unset when the plan is valid. */
	TSharedPtr<const FHtnPlanViolation> Violation;

	/** True when there is no violation. */
	bool IsValid() const { return !Violation.IsValid(); }
};
