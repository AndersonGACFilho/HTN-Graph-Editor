#pragma once

#include "CoreTypes.h"

/** Kind of a world value; values equal the native core's and C# WorldValueKind. */
enum class EHtnWorldValueKind : uint8
{
	Bool,
	Int,
	Float,
	String
};
