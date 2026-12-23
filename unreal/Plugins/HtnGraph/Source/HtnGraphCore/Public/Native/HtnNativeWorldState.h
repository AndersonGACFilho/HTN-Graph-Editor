#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "HtnError.h"
#include "Native/HtnNativeTrialScope.h"
#include "Native/HtnNativeUnsatisfiedCondition.h"
#include "Native/HtnNativeWorldStateView.h"
#include "Templates/PimplPtr.h"
#include "Templates/SharedPointer.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

class FHtnNativeDomain;

namespace UE::HtnGraph::Private
{
	struct FNativeAccess;
}

/**
 * A native world state of one domain: one slot per key, an overflow pool for run-time strings and an
 * undo log of nested trials. Single owner, move-only; copy with Copy().
 */
class HTNGRAPHCORE_API FHtnNativeWorldState
{
public:
	/** A state of Domain with every key missing. */
	explicit FHtnNativeWorldState(const TSharedRef<const FHtnNativeDomain>& Domain);
	FHtnNativeWorldState(FHtnNativeWorldState&& Other);
	FHtnNativeWorldState& operator=(FHtnNativeWorldState&& Other);
	FHtnNativeWorldState(const FHtnNativeWorldState&) = delete;
	FHtnNativeWorldState& operator=(const FHtnNativeWorldState&) = delete;
	~FHtnNativeWorldState();

	/** False once moved from; any other call on it is then a programming error (checkf). */
	bool IsValid() const { return Impl.IsValid(); }
	/** The domain of the state. */
	const FHtnNativeDomain& GetDomain() const;

	/** Number of keys present. */
	int32 Num() const;
	/** Counter incremented by every write and by every rollback that undid one. */
	int64 GetVersion() const;
	/** Number of open trials. */
	int32 GetTrialDepth() const;
	/** Whether Key has a value. */
	bool Contains(FName Key) const;
	/** Writes the value of a present key to OutValue; false when the key is missing or not a key of the domain. */
	bool TryGet(FName Key, FHtnWorldValue& OutValue) const;
	/** Writes Value at Key (the only write path); InvalidArgument when Key is not a key of the domain. */
	FHtnVoidResult Set(FName Key, const FHtnWorldValue& Value);
	/** Opens a nested trial; the scope rolls back on destruction unless committed. */
	[[nodiscard]] FHtnNativeTrialScope BeginTrial();
	/** Independent copy with no open trial and version 0. */
	FHtnNativeWorldState Copy() const;
	/** Read-only view of the state, as free logic receives it. */
	FHtnNativeWorldStateView GetView() const;
	/** "WorldState(a: 1, b: true)" with keys in ordinal order, as the C# core prints it. */
	FString ToString() const;

	/** Whether the constraint Constraint holds (C# Constraint.IsSatisfied). */
	THtnResult<bool> IsSatisfied(int32 Constraint) const;
	/** Whether every constraint holds, in order, stopping at the first failure (C# ConstraintEvaluation.AreSatisfied). */
	THtnResult<bool> AreSatisfied(TConstArrayView<int32> Constraints) const;
	/** Every failing condition, constraints and conditions in declaration order (C# FindUnsatisfied). */
	THtnResult<TArray<FHtnNativeUnsatisfiedCondition>> FindUnsatisfied(TConstArrayView<int32> Constraints) const;
	/** The keys of the failing conditions, distinct, in order of first appearance (C# FindUnsatisfiedKeys). */
	THtnResult<TArray<FName>> FindUnsatisfiedKeys(TConstArrayView<int32> Constraints) const;
	/** Applies the effect set EffectSet; not atomic (C# EffectSet.Apply). */
	FHtnVoidResult ApplyEffectSet(int32 EffectSet);

private:
	friend struct UE::HtnGraph::Private::FNativeAccess;
	struct FImpl;

	explicit FHtnNativeWorldState(TPimplPtr<FImpl> InImpl);

	TPimplPtr<FImpl> Impl;
};
