#include "Execution/HtnPlanViolation.h"

#include "Misc/AssertionMacros.h"

FHtnPlanViolation::FHtnPlanViolation(const EHtnPlanViolationKind InKind, const int32 InPlanIndex, TSharedRef<const FHtnNativeWorldState> InStateBeforeViolation,
                                     const int32 InReplanTarget, const int32 InMethod, const int32 InTask, TArray<FHtnNativeUnsatisfiedCondition> InFailedConditions,
                                     TArray<FName> InFailedConditionKeys)
    : Kind(InKind), PlanIndex(InPlanIndex), StateBeforeViolation(MoveTemp(InStateBeforeViolation)), ReplanTarget(InReplanTarget), Method(InMethod), Task(InTask),
      FailedConditions(MoveTemp(InFailedConditions)), FailedConditionKeys(MoveTemp(InFailedConditionKeys))
{
	checkf(Kind != EHtnPlanViolationKind::UnjustifiedMethod || Method != INDEX_NONE, TEXT("An unjustified method needs its method."));
	checkf(Kind != EHtnPlanViolationKind::InfeasibleTask || Task != INDEX_NONE, TEXT("An infeasible task needs its task."));
}
