#pragma once

#include "CoreTypes.h"
#include "HtnError.h"
#include "Native/HtnNativeStatus.h"

/** The mapping from native core statuses to error kinds; messages come from the native core. */
struct HTNGRAPHCORE_API FHtnNativeErrors
{
	/** The C# core's message for a change after the domain was built (the native core words it too). */
	static constexpr const TCHAR* FrozenMessage = TEXT("The builder has already built its domain");
	/** The C# core's message for a reentrant plan call (the native core leaves it unworded). */
	static constexpr const TCHAR* ReentrantMessage = TEXT("Planner.Plan is not reentrant.");

	/** The error kind of a failed status; checkf for Ok and NoPlan, which are not failures. */
	static EHtnErrorKind KindOf(EHtnNativeStatus Status);
};
