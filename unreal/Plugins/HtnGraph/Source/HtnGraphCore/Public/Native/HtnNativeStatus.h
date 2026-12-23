#pragma once

#include "CoreTypes.h"

/** Outcome code of a native core call; values equal htn::Status and the C ABI's HTN_* codes. */
enum class EHtnNativeStatus : int32
{
	Ok = 0,
	NoPlan = 1,
	Argument = -1,
	Capacity = -2,
	InvalidId = -3,
	DuplicateId = -4,
	Type = -5,
	MissingKey = -6,
	Overflow = -7,
	Callback = -8,
	OutOfMemory = -9,
	Frozen = -10,
	Unsupported = -11,
	Reentrant = -12,
	DivideByZero = -13,
	InvalidOperation = -14,
	NotFound = -15,
	Definition = -16,
	MethodOrdering = -17,
	UnknownTaskType = -18,
};
