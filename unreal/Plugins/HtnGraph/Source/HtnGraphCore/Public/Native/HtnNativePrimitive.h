#pragma once

#include "Containers/Array.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "UObject/NameTypes.h"

/** A primitive task of a native domain: a leaf bound to an action. */
struct FHtnNativePrimitive
{
	int32 Index = INDEX_NONE;
	FName Id;
	FString Name;
	/** Stable action ID; NAME_None when no action is bound. */
	FName ActionId;
	/** Constraint ids, in declaration order. */
	TArray<int32> Preconditions;
	/** Effect set ids, in application order. */
	TArray<int32> EffectSets;
};
