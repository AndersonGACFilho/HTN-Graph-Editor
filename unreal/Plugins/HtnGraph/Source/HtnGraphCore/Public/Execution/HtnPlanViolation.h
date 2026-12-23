#pragma once

#include "Containers/Array.h"
#include "CoreTypes.h"
#include "Native/HtnNativeUnsatisfiedCondition.h"
#include "Native/HtnNativeWorldState.h"
#include "Templates/SharedPointer.h"
#include "UObject/NameTypes.h"

/** Kind of a plan violation (C# PlanViolationKind; fixtures write INFEASIBLE_TASK and UNJUSTIFIED_METHOD). */
enum class EHtnPlanViolationKind : uint8
{
	/** A primitive task's preconditions no longer hold where it would execute. */
	InfeasibleTask,
	/** A method's conditions no longer hold where its span is validated. */
	UnjustifiedMethod,
};

/**
 * First point at which the remaining plan stopped being valid (C# PlanViolation). Built only by the validator and
 * shared as const by validations, tick results and debug data. Methods, compounds and primitives are indices of the
 * plan's native domain.
 */
struct HTNGRAPHCORE_API FHtnPlanViolation
{
	/** checkf when Kind's element is missing (an unjustified method without its method, an infeasible task without its task). */
	FHtnPlanViolation(EHtnPlanViolationKind InKind, int32 InPlanIndex, TSharedRef<const FHtnNativeWorldState> InStateBeforeViolation,
	                  int32 InReplanTarget, int32 InMethod, int32 InTask, TArray<FHtnNativeUnsatisfiedCondition> InFailedConditions,
	                  TArray<FName> InFailedConditionKeys);

	EHtnPlanViolationKind Kind;
	/** Position in the remaining plan where validation stopped. */
	int32 PlanIndex = 0;
	/** Independent copy of the simulated state reaching that position. */
	TSharedRef<const FHtnNativeWorldState> StateBeforeViolation;
	/** Compound to decompose again, or INDEX_NONE when no record contains the position. */
	int32 ReplanTarget = INDEX_NONE;
	/** Method whose conditions failed (UnjustifiedMethod), else INDEX_NONE. */
	int32 Method = INDEX_NONE;
	/** Primitive that cannot execute (InfeasibleTask), else INDEX_NONE. */
	int32 Task = INDEX_NONE;
	/** Conditions that failed, with the constraint each belongs to and the value found, in check order. */
	TArray<FHtnNativeUnsatisfiedCondition> FailedConditions;
	/** Distinct keys of the failed conditions, first appearance order (the spec's report). */
	TArray<FName> FailedConditionKeys;
};
