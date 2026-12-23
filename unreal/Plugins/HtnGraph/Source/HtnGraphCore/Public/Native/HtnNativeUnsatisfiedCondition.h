#pragma once

#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Misc/Optional.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

/** One entry of an unsatisfied-condition report: a failed condition, or free logic that did not hold. */
struct FHtnNativeUnsatisfiedCondition
{
	/** Constraint id. */
	int32 Constraint = INDEX_NONE;
	/** Index of the failed condition in the constraint; INDEX_NONE for free logic. */
	int32 Condition = INDEX_NONE;
	/** Key of the condition; NAME_None for free logic. */
	FName Key;
	/** The key's value when present. */
	TOptional<FHtnWorldValue> Actual;
	/** "Has Ammo: Ammo > 0 (actual 0)", as the C# core prints it. */
	FString Text;

	/** True for a free-logic constraint (no condition, no key). */
	bool IsOpaque() const { return Condition < 0; }
	/** True when the condition failed because its key was missing. */
	bool IsKeyMissing() const { return !IsOpaque() && !Actual.IsSet(); }
};
