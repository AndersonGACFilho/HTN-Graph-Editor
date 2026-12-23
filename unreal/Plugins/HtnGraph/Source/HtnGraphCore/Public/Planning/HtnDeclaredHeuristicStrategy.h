#pragma once

#include "Containers/Array.h"
#include "Containers/Map.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Planning/HtnMethodScore.h"
#include "Planning/HtnMethodSelectionStrategy.h"
#include "Templates/PimplPtr.h"
#include "UObject/NameTypes.h"

/**
 * Orders methods by scores declared per method ID (C# DeclaredHeuristicStrategy): each score evaluated once,
 * in input order; unscored methods score 0; ties keep port order; a NaN score is an InvalidOperation error.
 * Its buffers and last scores are reused, so an instance orders for one call at a time; agents may share it
 * on one thread when its scores are pure. Move-only.
 */
class HTNGRAPHCORE_API FHtnDeclaredHeuristicStrategy final : public IHtnMethodSelectionStrategy
{
public:
	/** Score of a method without a declared score. */
	static constexpr double UnscoredValue = 0.0;

	/** Copies the scores; every function score must be bound (checkf). */
	explicit FHtnDeclaredHeuristicStrategy(const TMap<FName, FHtnMethodScore>& Scores);
	FHtnDeclaredHeuristicStrategy(FHtnDeclaredHeuristicStrategy&& Other);
	FHtnDeclaredHeuristicStrategy& operator=(FHtnDeclaredHeuristicStrategy&& Other);
	FHtnDeclaredHeuristicStrategy(const FHtnDeclaredHeuristicStrategy&) = delete;
	FHtnDeclaredHeuristicStrategy& operator=(const FHtnDeclaredHeuristicStrategy&) = delete;
	virtual ~FHtnDeclaredHeuristicStrategy() override;

	/** IDs with a declared score, in declaration order. */
	TArray<FName> GetScoredMethodIds() const;
	/** Scored IDs matching no method of Domain, sorted by text (ordinal, case-sensitive). */
	TArray<FName> FindUnknownMethodIds(const FHtnNativeDomain& Domain) const;
	virtual FHtnVoidResult OrderMethods(const FHtnNativeDomain& Domain, int32 Compound, TConstArrayView<int32> FeasibleMethods,
	                                    int32 Depth, const FHtnNativeWorldStateView& State, TArray<int32>& OutOrdered) override;
	virtual FString GetDebugName() const override { return TEXT("DeclaredHeuristicStrategy"); }
	/** Scores of the last call, one per method in returned order (none after an error); diagnostics for the debugger. */
	TConstArrayView<double> GetLastScores() const;

private:
	struct FImpl;

	TPimplPtr<FImpl> Impl;
};
