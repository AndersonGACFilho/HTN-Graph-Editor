#pragma once

#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Native/HtnNativeMethodBuilder.h"
#include "UObject/NameTypes.h"

class FHtnNativeDomainBuilder;

/** Declares the methods of one compound (C# CompoundBuilder); valid while its domain builder lives. */
class HTNGRAPHCORE_API FHtnNativeCompoundBuilder
{
public:
	/** Tags the compound as a Behavior. */
	FHtnNativeCompoundBuilder& Behavior();
	/** Declares the next method (port); Id defaults to "<compound id>." plus the ID derived from Name. */
	FHtnNativeMethodBuilder Method(const FString& Name, FName Id = NAME_None);
	/** Returns to the domain builder. */
	FHtnNativeDomainBuilder& End();
	/** Declaration index of the compound (INDEX_NONE after a failed declaration). */
	int32 GetIndex() const { return Index; }

private:
	friend class FHtnNativeDomainBuilder;
	friend class FHtnNativeMethodBuilder;
	FHtnNativeCompoundBuilder(FHtnNativeDomainBuilder& InOwner, int32 InIndex)
	    : Owner(&InOwner), Index(InIndex) {}

	FHtnNativeDomainBuilder* Owner;
	int32 Index;
};
