#pragma once

#include "Containers/Array.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Native/HtnNativeTaskRef.h"
#include "UObject/NameTypes.h"

/** A method of a native domain: one way to decompose its compound. */
struct FHtnNativeMethod
{
	int32 Index = INDEX_NONE;
	FName Id;
	FString Name;
	/** Index of the compound whose methods include it. */
	int32 Compound = INDEX_NONE;
	/** Constraint ids that justify starting the method. */
	TArray<int32> Preconditions;
	/** Constraint ids that justify continuing the method. */
	TArray<int32> Invariants;
	/** Subtasks in port order. */
	TArray<FHtnNativeTaskRef> Subtasks;
};
