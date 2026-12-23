#pragma once

#include "Containers/Array.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Effects/HtnEffectType.h"
#include "Native/HtnNativeEffect.h"

/** An effect set of a native domain's library: named effects, or named free logic. */
struct FHtnNativeEffectSet
{
	/** Library id. */
	int32 Id = INDEX_NONE;
	FString Name;
	EHtnEffectType Type = EHtnEffectType::PlanOnly;
	/** True for free logic, whose effects are not visible as data. */
	bool bIsOpaque = false;
	/** Where the free logic lives; empty for data. */
	FString Origin;
	/** Effects in application order; empty for free logic. */
	TArray<FHtnNativeEffect> Effects;
};
