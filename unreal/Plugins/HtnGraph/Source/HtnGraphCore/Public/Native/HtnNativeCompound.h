#pragma once

#include "Containers/Array.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "UObject/NameTypes.h"

/** A compound task of a native domain. */
struct FHtnNativeCompound
{
	int32 Index = INDEX_NONE;
	FName Id;
	FString Name;
	/** Behavior tag: orders tool lists only; the planner ignores it. */
	bool bIsBehavior = false;
	/** Method indices in port order. */
	TArray<int32> Methods;
};
