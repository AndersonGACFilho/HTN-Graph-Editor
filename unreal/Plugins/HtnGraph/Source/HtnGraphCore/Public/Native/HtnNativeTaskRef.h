#pragma once

#include "CoreTypes.h"
#include "Domain/HtnTaskKind.h"

/** A primitive or a compound of a native domain by index. */
struct FHtnNativeTaskRef
{
	EHtnTaskKind Kind = EHtnTaskKind::Primitive;
	int32 Index = INDEX_NONE;

	/** The primitive at Index. */
	static FHtnNativeTaskRef Primitive(int32 Index) { return {EHtnTaskKind::Primitive, Index}; }
	/** The compound at Index. */
	static FHtnNativeTaskRef Compound(int32 Index) { return {EHtnTaskKind::Compound, Index}; }

	/** Same kind and index. */
	bool operator==(const FHtnNativeTaskRef& Other) const { return Kind == Other.Kind && Index == Other.Index; }
};
