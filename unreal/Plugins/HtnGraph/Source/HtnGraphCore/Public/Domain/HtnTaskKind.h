#pragma once

#include "CoreTypes.h"

/** Kind of a task; values equal the native core's TaskKind. */
enum class EHtnTaskKind : uint8
{
	Primitive,
	Compound
};
