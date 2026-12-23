#pragma once

#include "CoreTypes.h"

/** Operator of an effect on one key; values equal the native core's and C# EffectOperator. */
enum class EHtnEffectOperator : uint8
{
	Set,
	Add,
	Subtract,
	Multiply,
	Divide,
	Modulo,
	Power,
	FloorDivide,
	Not
};
