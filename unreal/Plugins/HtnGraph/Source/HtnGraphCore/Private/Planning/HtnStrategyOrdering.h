#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "CoreTypes.h"
#include "HtnError.h"
#include "Native/HtnNativeAccess.h"

namespace UE::HtnGraph::Private
{
	/**
	 * Runs a core strategy on adapter types: OutOrdered is emptied, sized to the input and filled by the core
	 * (no allocation once it has the capacity); on failure it is emptied and the error returned, a score
	 * function's own error first. Context names the domain's keys and receives score function errors.
	 */
	FHtnVoidResult OrderWithCore(htn::MethodSelectionStrategy& Strategy, const FHtnNativeDomain& Domain, int32 Compound,
	                             TConstArrayView<int32> FeasibleMethods, int32 Depth, const FHtnNativeWorldStateView& State,
	                             TArray<int32>& OutOrdered, FCallContext& Context, htn::ErrorInfo& OutError);
} // namespace UE::HtnGraph::Private
