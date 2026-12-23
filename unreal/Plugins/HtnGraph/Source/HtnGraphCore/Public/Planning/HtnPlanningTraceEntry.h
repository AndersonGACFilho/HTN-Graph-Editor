#pragma once

#include "Containers/Array.h"
#include "CoreTypes.h"
#include "Native/HtnNativeTaskRef.h"
#include "Native/HtnNativeUnsatisfiedCondition.h"

/** Kind of a planning trace entry (C# PlanningTraceKind). */
enum class EHtnPlanningTraceKind : uint8
{
	/** A root task is about to be planned. */
	RootStarted,
	/** A compound task was expanded and the strategy returned its order. */
	CompoundExpanded,
	/** A method's decomposition succeeded. */
	MethodApplied,
	/** A method's decomposition failed and was rolled back. */
	MethodFailed,
	/** A primitive task was added to the plan. */
	PrimitivePlanned,
	/** A primitive task's preconditions failed. */
	PrimitiveRejected,
	/** A compound task was not expanded because of the depth limit. */
	DepthLimitReached,
	/** The first root that could not be planned. */
	RootUnplanned
};

/** A method filtered out with its failed conditions, preconditions then invariants (C# InfeasibleMethod). */
struct FHtnInfeasibleMethod
{
	int32 Method = INDEX_NONE;
	TArray<FHtnNativeUnsatisfiedCondition> FailedConditions;
};

/** One step of the search (C# PlanningTraceEntry); created only by the planner. Methods are indices of its domain. */
struct FHtnPlanningTraceEntry
{
	EHtnPlanningTraceKind Kind = EHtnPlanningTraceKind::RootStarted;
	/** Root, compound or primitive concerned (index INDEX_NONE for a null root). */
	FHtnNativeTaskRef Task;
	int32 Depth = 0;
	/** Method applied or failed (MethodApplied, MethodFailed). */
	int32 Method = INDEX_NONE;
	/** Feasible methods in port order (CompoundExpanded). */
	TArray<int32> FeasibleMethods;
	/** Order the strategy returned (CompoundExpanded). */
	TArray<int32> OfferedMethods;
	/** Methods filtered out (CompoundExpanded). */
	TArray<FHtnInfeasibleMethod> InfeasibleMethods;
	/** Failed preconditions of a rejected primitive (PrimitiveRejected). */
	TArray<FHtnNativeUnsatisfiedCondition> FailedConditions;
	/** Plan index of a planned primitive or start of an applied method. */
	int32 StartIndex = INDEX_NONE;
	/** End of an applied method's span. */
	int32 EndIndex = INDEX_NONE;
};
