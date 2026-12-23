#pragma once

#include "CoreTypes.h"

/** Comparison operator of a condition; values equal the native core's and C# ConditionOperator. */
enum class EHtnConditionOperator : uint8
{
	Equal,
	NotEqual,
	Greater,
	Less,
	GreaterOrEqual,
	LessOrEqual
};
