#pragma once

#include "CoreTypes.h"
#include "HtnError.h"

/** Limits that keep one planning call bounded (C# PlannerOptions). */
class HTNGRAPHCORE_API FHtnPlannerOptions
{
public:
	/** Default number of nested compound levels a plan may expand. */
	static constexpr int32 DefaultMaxDepth = 64;
	/** Largest accepted depth limit. */
	static constexpr int32 MaxSupportedDepth = 1024;

	/** Options with DefaultMaxDepth. */
	FHtnPlannerOptions() = default;

	/** InvalidArgument (`MaxDepth must lie in [1, 1024], got <value>.`) when MaxDepth is outside [1, MaxSupportedDepth]. */
	static THtnResult<FHtnPlannerOptions> Make(int32 MaxDepth);

	/** A compound task is expanded only when its depth is lower than this value. */
	int32 GetMaxDepth() const { return MaxDepth; }

private:
	explicit FHtnPlannerOptions(int32 InMaxDepth) : MaxDepth(InMaxDepth) {}

	int32 MaxDepth = DefaultMaxDepth;
};
