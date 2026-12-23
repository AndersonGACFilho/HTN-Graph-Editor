#pragma once

#include "Containers/ArrayView.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Native/HtnNativeUnsatisfiedCondition.h"
#include "UObject/NameTypes.h"

class FHtnNativeDomain;

/** Formats failed conditions and id lists the way log lines show them (C# HtnLogFormat). */
struct HTNGRAPHCORE_API FHtnLogFormat
{
	/**
	 * Comma-separated conditions inside brackets, each as its condition's text in Domain (C# Condition.ToString), a
	 * free-logic entry as its own text: "[ammo > 0, has_key = true]".
	 */
	static FString Conditions(const FHtnNativeDomain& Domain, TConstArrayView<FHtnNativeUnsatisfiedCondition> Failed);
	/** Comma-separated ids inside brackets: "[a, b, c]". */
	static FString Ids(TConstArrayView<FName> Ids);
};
