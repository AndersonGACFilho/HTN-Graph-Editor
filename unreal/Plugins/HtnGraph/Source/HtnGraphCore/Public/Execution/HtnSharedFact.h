#pragma once

#include "CoreTypes.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

/** A fact published to every agent listening on a channel (C# SharedFact). */
struct HTNGRAPHCORE_API FHtnSharedFact
{
	/** World state key; NAME_None is not a key. */
	FName Key;
	/** Value written to the listening blackboards. */
	FHtnWorldValue Value;

	/** Same key and strictly equal value (FHtnWorldValue::StrictEquals). */
	bool operator==(const FHtnSharedFact& Other) const;
};
