#include "Planning/HtnStrategyOrdering.h"

#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeWorldStateView.h"

#include <cstdint>
#include <span>
#include <type_traits>

static_assert(std::is_same_v<int32, int32_t>, "Method indices cross to the core without conversion.");

namespace UE::HtnGraph::Private
{
	FHtnVoidResult OrderWithCore(htn::MethodSelectionStrategy& Strategy, const FHtnNativeDomain& Domain, const int32 Compound,
	                             const TConstArrayView<int32> FeasibleMethods, const int32 Depth, const FHtnNativeWorldStateView& State,
	                             TArray<int32>& OutOrdered, FCallContext& Context, htn::ErrorInfo& OutError)
	{
		OutOrdered.Reset();
		OutOrdered.SetNumUninitialized(FeasibleMethods.Num(), EAllowShrinking::No);
		const htn::Domain& NativeDomain = FNativeAccess::Native(Domain);
		const htn::Status Status = Strategy.order_methods(
		    NativeDomain, Compound, std::span<const int32_t>(FeasibleMethods.GetData(), static_cast<std::size_t>(FeasibleMethods.Num())), Depth,
		    FNativeAccess::Native(State), &Context, std::span<int32_t>(OutOrdered.GetData(), static_cast<std::size_t>(OutOrdered.Num())), OutError);
		if (Status == htn::Status::Ok)
		{
			return MakeValue();
		}
		OutOrdered.Reset();
		if (Context.Error != nullptr && Context.Error->IsSet())
		{
			FHtnError Captured = MoveTemp(Context.Error->GetValue());
			Context.Error->Reset();
			return MakeError(MoveTemp(Captured));
		}
		return MakeError(ToHtnError(OutError, &NativeDomain, &Domain.GetKeys()));
	}
} // namespace UE::HtnGraph::Private
