#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "Containers/Map.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "HtnError.h"
#include "Native/HtnKeyTable.h"
#include "Native/HtnNativeCompound.h"
#include "Native/HtnNativeConstraint.h"
#include "Native/HtnNativeEffectSet.h"
#include "Native/HtnNativeMethod.h"
#include "Native/HtnNativePrimitive.h"
#include "Native/HtnNativeValidationReport.h"
#include "Templates/PimplPtr.h"
#include "UObject/NameTypes.h"

namespace UE::HtnGraph::Private
{
	struct FNativeAccess;
}

/**
 * A built native domain: immutable, owned through TSharedRef<const FHtnNativeDomain> and shared
 * read-only by states, planners and agents on any thread. Created only by FHtnNativeDomainBuilder.
 * IDs, names and the library contents are converted from the core once, when the domain is created.
 */
class HTNGRAPHCORE_API FHtnNativeDomain
{
public:
	FHtnNativeDomain(const FHtnNativeDomain&) = delete;
	FHtnNativeDomain& operator=(const FHtnNativeDomain&) = delete;
	~FHtnNativeDomain();

	/** Stable domain ID (one segment). */
	FName GetId() const { return Id; }
	/** Display name. */
	const FString& GetName() const { return Name; }
	/** The world state keys of the domain. */
	const FHtnKeyTable& GetKeys() const { return Keys; }

	/** Constraints of the library, by id. */
	TConstArrayView<FHtnNativeConstraint> GetConstraints() const { return Constraints; }
	/** Effect sets of the library, by id. */
	TConstArrayView<FHtnNativeEffectSet> GetEffectSets() const { return EffectSets; }
	/** Every compound: declared ones first, then the ones reached through methods and includes. */
	TConstArrayView<FHtnNativeCompound> GetCompounds() const { return Compounds; }
	/** Every method, compound by compound, in port order. */
	TConstArrayView<FHtnNativeMethod> GetMethods() const { return Methods; }
	/** Every primitive reached through methods, in discovery order. */
	TConstArrayView<FHtnNativePrimitive> GetPrimitives() const { return Primitives; }

	/** The id of the constraint named Name (ordinal), or INDEX_NONE. */
	int32 FindConstraint(const FString& ConstraintName) const;
	/** The id of the constraint named Name, or NotFound with the core's message. */
	THtnResult<int32> GetConstraint(const FString& ConstraintName) const;
	/** The id of the effect set named Name (ordinal), or INDEX_NONE. */
	int32 FindEffectSet(const FString& EffectSetName) const;
	/** The id of the effect set named Name, or NotFound with the core's message. */
	THtnResult<int32> GetEffectSet(const FString& EffectSetName) const;
	/** The index of the compound with this ID, or INDEX_NONE. */
	int32 FindCompound(FName TaskId) const;
	/** The index of the primitive with this ID, or INDEX_NONE. */
	int32 FindPrimitive(FName TaskId) const;
	/** The index of the method with this ID, or INDEX_NONE. */
	int32 FindMethod(FName MethodId) const;

	/** Validates the domain without an action catalog (the unregistered-action rule is skipped). */
	FHtnNativeValidationReport Validate() const;
	/** Validates the domain; actions not in RegisteredActionIds are reported. */
	FHtnNativeValidationReport Validate(TConstArrayView<FName> RegisteredActionIds) const;

	/** "Domain(id)". */
	FString ToString() const;

private:
	friend struct UE::HtnGraph::Private::FNativeAccess;
	struct FImpl;

	explicit FHtnNativeDomain(TPimplPtr<FImpl> InImpl, FHtnKeyTable InKeys);
	FHtnNativeValidationReport ValidateWith(const TConstArrayView<FName>* RegisteredActionIds) const;

	TPimplPtr<FImpl> Impl;
	FName Id;
	FString Name;
	FHtnKeyTable Keys;
	TArray<FHtnNativeConstraint> Constraints;
	TArray<FHtnNativeEffectSet> EffectSets;
	TArray<FHtnNativeCompound> Compounds;
	TArray<FHtnNativeMethod> Methods;
	TArray<FHtnNativePrimitive> Primitives;
	TMap<FName, int32> CompoundsById;
	TMap<FName, int32> PrimitivesById;
	TMap<FName, int32> MethodsById;
};
