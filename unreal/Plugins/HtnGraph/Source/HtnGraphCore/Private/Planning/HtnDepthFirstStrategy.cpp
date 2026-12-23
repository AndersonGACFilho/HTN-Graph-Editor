#include "Planning/HtnDepthFirstStrategy.h"

#include "Planning/HtnStrategyOrdering.h"

FHtnVoidResult FHtnDepthFirstStrategy::OrderMethods(const FHtnNativeDomain& Domain, const int32 Compound, const TConstArrayView<int32> FeasibleMethods,
                                                    const int32 Depth, const FHtnNativeWorldStateView& State, TArray<int32>& OutOrdered)
{
	using namespace UE::HtnGraph::Private;
	// The core strategy is stateless: a local instance costs nothing and keeps this class shareable.
	htn::DepthFirstStrategy Core;
	FCallContext Context{&Domain.GetKeys()};
	htn::ErrorInfo Error;
	return OrderWithCore(Core, Domain, Compound, FeasibleMethods, Depth, State, OutOrdered, Context, Error);
}
