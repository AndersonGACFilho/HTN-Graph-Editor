#pragma once

#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Effects/HtnEffectType.h"
#include "HtnError.h"
#include "Misc/SourceLocation.h"
#include "Native/HtnNativeCompoundBuilder.h"
#include "Native/HtnNativeWorldStateView.h"
#include "Native/HtnNativeWorldStateWriter.h"
#include "Templates/Function.h"
#include "Templates/PimplPtr.h"
#include "Templates/SharedPointer.h"
#include "UObject/NameTypes.h"

class FHtnNativeConditionListBuilder;
class FHtnNativeDomain;
class FHtnNativeEffectListBuilder;

namespace UE::HtnGraph::Private
{
	struct FNativeAccess;
}

/**
 * Builds one native domain from code (C# DomainBuilder) over the core's fluent htn::DomainBuilder.
 * The C# builder throws at the faulty call; this one keeps the first failure, ignores every later
 * call, and Build returns it. Single owner, move-only; Build succeeds once, and every call after it
 * makes Build return the core's frozen error.
 */
class HTNGRAPHCORE_API FHtnNativeDomainBuilder
{
public:
	/** Starts a domain; Id defaults to the ID derived from Name (FHtnStableId::FromName). */
	explicit FHtnNativeDomainBuilder(const FString& Name, FName Id = NAME_None);
	FHtnNativeDomainBuilder(FHtnNativeDomainBuilder&& Other);
	FHtnNativeDomainBuilder& operator=(FHtnNativeDomainBuilder&& Other);
	FHtnNativeDomainBuilder(const FHtnNativeDomainBuilder&) = delete;
	FHtnNativeDomainBuilder& operator=(const FHtnNativeDomainBuilder&) = delete;
	~FHtnNativeDomainBuilder();

	/** False once moved from; any other call on it is then a programming error (checkf). */
	bool IsValid() const { return Impl.IsValid(); }

	/** Interns a world state key and returns its id (the same id for the same FName); INDEX_NONE once a failure is kept. */
	int32 Key(FName Name);
	/** Registers a named data constraint for references by name (C# AddConstraint(Constraint.Named(...))). */
	FHtnNativeDomainBuilder& AddConstraint(const FString& Name, TFunctionRef<void(FHtnNativeConditionListBuilder&)> Define);
	/** Registers a named free-logic constraint (C# Constraint.Custom); the origin is the caller's file and line. */
	FHtnNativeDomainBuilder& AddCustomConstraint(const FString& Name, FHtnNativeConstraintFunction Check,
	                                             UE::FSourceLocation Location = UE::FSourceLocation::Current());
	/** Registers a named data effect set (C# AddEffectSet(EffectSet.Named(...))). */
	FHtnNativeDomainBuilder& AddEffectSet(const FString& Name, EHtnEffectType Type, TFunctionRef<void(FHtnNativeEffectListBuilder&)> Define);
	/** Registers a named free-logic effect set (C# EffectSet.Custom); the origin is the caller's file and line. */
	FHtnNativeDomainBuilder& AddCustomEffectSet(const FString& Name, EHtnEffectType Type, FHtnNativeEffectFunction Apply,
	                                            UE::FSourceLocation Location = UE::FSourceLocation::Current());
	/** Declares a compound task; Id defaults to the ID derived from Name. */
	FHtnNativeCompoundBuilder Compound(const FString& Name, FName Id = NAME_None);
	/** Includes every element of a built domain under qualified IDs and names (C# Include). */
	FHtnNativeDomainBuilder& Include(const TSharedRef<const FHtnNativeDomain>& Other);
	/**
	 * Resolves every reference and builds the domain: the kept failure, or a DomainDefinition error
	 * listing every problem with the C# texts.
	 */
	THtnResult<TSharedRef<const FHtnNativeDomain>> Build();

private:
	friend struct UE::HtnGraph::Private::FNativeAccess;
	struct FImpl;

	TPimplPtr<FImpl> Impl;
};
