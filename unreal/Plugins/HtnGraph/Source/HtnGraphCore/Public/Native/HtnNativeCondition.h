#pragma once

#include "Conditions/HtnConditionOperator.h"
#include "Containers/UnrealString.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

/** One condition of a native domain's constraint, read back from the core. */
struct FHtnNativeCondition
{
	FName Key;
	EHtnConditionOperator Operator = EHtnConditionOperator::Equal;
	FHtnWorldValue Expected;
	/** Text as the C# core prints it ("Ammo > 0", "Name = \"Bob\""). */
	FString Text;
};
