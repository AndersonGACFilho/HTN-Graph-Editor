#pragma once

#include "Containers/Array.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Domain/HtnValidationSeverity.h"
#include "Native/HtnNativeValidationIssue.h"

/** Issues of a native domain: errors, then warnings, then infos (C# ValidationReport). */
struct HTNGRAPHCORE_API FHtnNativeValidationReport
{
	/** The issues, errors first. */
	TArray<FHtnNativeValidationIssue> Issues;
	/** One issue per line; "No issues." when empty. */
	FString Text;

	/** Whether there is at least one error. */
	bool HasErrors() const { return Num(EHtnValidationSeverity::Error) > 0; }
	/** Number of issues with the severity. */
	int32 Num(EHtnValidationSeverity Severity) const;
	/** The issues with Code, in report order. */
	TArray<FHtnNativeValidationIssue> WithCode(const FString& Code) const;
};
