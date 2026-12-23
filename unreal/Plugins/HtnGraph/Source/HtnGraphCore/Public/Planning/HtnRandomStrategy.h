#pragma once

#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Planning/HtnMethodSelectionStrategy.h"
#include "Templates/Function.h"
#include "Templates/PimplPtr.h"

/**
 * Orders methods by one uniform draw each, in input order, ties kept in port order (C# RandomStrategy),
 * from the native core's reproduction of .NET's seeded System.Random: for the same seed and calls it gives
 * the orders of the C# core and of the Unity adapter. Belongs to one agent. Move-only.
 */
class HTNGRAPHCORE_API FHtnRandomStrategy final : public IHtnMethodSelectionStrategy
{
public:
	/** Creates a strategy whose orders are reproducible from Seed (as new System.Random(Seed)). */
	explicit FHtnRandomStrategy(int32 Seed);
	/** Creates a strategy whose draws come from NextDouble (values in [0, 1)); the counterpart of C#'s RandomStrategy(System.Random). */
	explicit FHtnRandomStrategy(TFunction<double()> NextDouble);
	FHtnRandomStrategy(FHtnRandomStrategy&& Other);
	FHtnRandomStrategy& operator=(FHtnRandomStrategy&& Other);
	FHtnRandomStrategy(const FHtnRandomStrategy&) = delete;
	FHtnRandomStrategy& operator=(const FHtnRandomStrategy&) = delete;
	virtual ~FHtnRandomStrategy() override;

	virtual FHtnVoidResult OrderMethods(const FHtnNativeDomain& Domain, int32 Compound, TConstArrayView<int32> FeasibleMethods,
	                                    int32 Depth, const FHtnNativeWorldStateView& State, TArray<int32>& OutOrdered) override;
	virtual FString GetDebugName() const override { return TEXT("RandomStrategy"); }
	/** Draws of the last call, one per method in input order; diagnostics for the debugger, never used for ordering. */
	TConstArrayView<double> GetLastDraws() const;

private:
	struct FImpl;

	TPimplPtr<FImpl> Impl;
};
