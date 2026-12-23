#pragma once

#include "Containers/UnrealString.h"
#include "Effects/HtnEffectOperator.h"
#include "Misc/Optional.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

/** One effect of a native domain's effect set, read back from the core. */
struct FHtnNativeEffect
{
	FName Key;
	EHtnEffectOperator Operator = EHtnEffectOperator::Set;
	/** Operand (Bool false for Not). */
	FHtnWorldValue Value;
	/** Start value of arithmetic on a missing key, when given. */
	TOptional<FHtnWorldValue> Default;
	/** Text as the C# core prints it ("Ammo - 1 (default 10)", "not WeaponReady"). */
	FString Text;
};
