#pragma once

#include "Containers/Array.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Native/HtnNativeCondition.h"

/** A constraint of a native domain's library: named conditions, or named free logic. */
struct FHtnNativeConstraint
{
	/** Library id. */
	int32 Id = INDEX_NONE;
	FString Name;
	/** True for free logic, whose conditions are not visible as data. */
	bool bIsOpaque = false;
	/** Where the free logic lives ("lambda at Domain.cpp:42"); empty for data. */
	FString Origin;
	/** Conditions in declaration order; empty for free logic. */
	TArray<FHtnNativeCondition> Conditions;
};
