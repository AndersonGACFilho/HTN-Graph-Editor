#pragma once

#include "CoreTypes.h"

/** Severity of a validation issue, most severe first; values equal C# ValidationSeverity. */
enum class EHtnValidationSeverity : uint8
{
	Error,
	Warning,
	Info
};
