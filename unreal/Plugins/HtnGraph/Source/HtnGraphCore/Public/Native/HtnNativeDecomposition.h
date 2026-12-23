#pragma once

#include "CoreTypes.h"

/** A method that succeeded in a plan: its primitives are the plan's tasks [Start, End). */
struct FHtnNativeDecomposition
{
	/** Method index in the domain. */
	int32 Method = INDEX_NONE;
	/** Compound index in the domain. */
	int32 Compound = INDEX_NONE;
	int32 Start = 0;
	int32 End = 0;
	int32 Depth = 0;
};
