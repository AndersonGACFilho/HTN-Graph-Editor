#pragma once

#include "Containers/StringView.h"
#include "CoreTypes.h"
#include "HtnError.h"
#include "UObject/NameTypes.h"

/** Stable ID grammar and helpers (C# StableId), computed by the native core. */
struct HTNGRAPHCORE_API FHtnStableId
{
	/** Whether Text is one segment: [a-z][a-z0-9_]*. */
	static bool IsValidSegment(FStringView Text);
	/** Whether Text is a task ID: segment("/"segment)*. */
	static bool IsValidTaskId(FStringView Text);
	/** Whether Text is a method ID: taskId "." segment. */
	static bool IsValidMethodId(FStringView Text);
	/**
	 * Derives a segment from a display name ("Já tem A e B" gives ja_tem_a_e_b) with the native core's
	 * Unicode decomposition tables; InvalidArgument with the C# message when none can be derived.
	 */
	static THtnResult<FName> FromName(FStringView Name);
	/** Prefixes a task or method ID with a qualifier ("combat", "attack.shoot" gives combat/attack.shoot). */
	static THtnResult<FName> Qualify(FName Prefix, FName Id);
};
