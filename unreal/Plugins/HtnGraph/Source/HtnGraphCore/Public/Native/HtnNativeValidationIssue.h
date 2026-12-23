#pragma once

#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Domain/HtnValidationElementKind.h"
#include "Domain/HtnValidationSeverity.h"

/** One validation finding, pointing at one element by kind and ID (a constraint or effect set by name). */
struct FHtnNativeValidationIssue
{
	EHtnValidationSeverity Severity = EHtnValidationSeverity::Error;
	FString Code;
	EHtnValidationElementKind ElementKind = EHtnValidationElementKind::Domain;
	FString ElementId;
	FString Message;
	/** "Warning [method-id-prefix-mismatch] Method attack.fire: message", as the C# core prints it. */
	FString Text;
};
