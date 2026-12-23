#pragma once

#include "CoreTypes.h"

/** Kind of element a validation issue points at; values equal C# ValidationElementKind. */
enum class EHtnValidationElementKind : uint8
{
	Domain,
	Compound,
	Method,
	Primitive,
	Constraint,
	EffectSet
};
