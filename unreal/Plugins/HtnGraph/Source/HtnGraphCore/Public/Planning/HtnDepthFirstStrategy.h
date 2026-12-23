#pragma once

#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Planning/HtnMethodSelectionStrategy.h"

/** Keeps port order (C# DepthFirstStrategy); stateless, so one instance may serve any number of agents and threads. */
class HTNGRAPHCORE_API FHtnDepthFirstStrategy final : public IHtnMethodSelectionStrategy
{
public:
	virtual FHtnVoidResult OrderMethods(const FHtnNativeDomain& Domain, int32 Compound, TConstArrayView<int32> FeasibleMethods,
	                                    int32 Depth, const FHtnNativeWorldStateView& State, TArray<int32>& OutOrdered) override;
	virtual FString GetDebugName() const override { return TEXT("DepthFirstStrategy"); }
};
