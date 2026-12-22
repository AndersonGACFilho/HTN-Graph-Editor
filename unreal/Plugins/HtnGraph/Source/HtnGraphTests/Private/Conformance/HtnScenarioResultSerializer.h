#pragma once

#include "Containers/UnrealString.h"
#include "Dom/JsonValue.h"
#include "Templates/SharedPointer.h"

/** Writes any part of a result as canonical JSON text for comparison. */
struct FHtnScenarioResultSerializer
{
	/** Canonical text: object keys in the fixture's field order, floats rounded to 6 decimals, two-space indent, LF. */
	static FString Serialize(const TSharedPtr<FJsonValue>& ResultPart);
};
