#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "CoreTypes.h"
#include "Containers/UnrealString.h"
#include "HtnError.h"

class FHtnNativeDomain;
class FHtnNativeWorldStateView;

/** Orders the feasible methods of a compound task before the planner explores them (C# IMethodSelectionStrategy). */
class HTNGRAPHCORE_API IHtnMethodSelectionStrategy
{
public:
	virtual ~IHtnMethodSelectionStrategy() = default;

	/**
	 * Writes the feasible methods, in the order the planner must try them, to OutOrdered (emptied first): a
	 * permutation of FeasibleMethods. Never writes the state.
	 * @param Domain The domain the compound and methods belong to.
	 * @param Compound Index of the compound being decomposed.
	 * @param FeasibleMethods Method indices whose preconditions and invariants hold, in port order.
	 * @param Depth Decomposition depth of the compound; 0 for a root.
	 * @param State Simulated state at the point of decomposition (a state of Domain); read-only.
	 * @param OutOrdered Receives the order; empty after an error.
	 */
	virtual FHtnVoidResult OrderMethods(const FHtnNativeDomain& Domain, int32 Compound, TConstArrayView<int32> FeasibleMethods,
	                                    int32 Depth, const FHtnNativeWorldStateView& State, TArray<int32>& OutOrdered) = 0;

	/** Name of the strategy in the planner's method-ordering message; the built-in strategies return the C# type name. */
	virtual FString GetDebugName() const { return TEXT("strategy"); }
};
