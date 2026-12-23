#include "Planning/HtnRandomStrategy.h"

#include "Planning/HtnStrategyOrdering.h"

#include <optional>

namespace UE::HtnGraph::Private
{
	namespace
	{
		/** A generator whose draws come from engine code (the counterpart of a System.Random subclass). */
		class FFunctionRandom final : public htn::SystemRandom
		{
		public:
			explicit FFunctionRandom(TFunction<double()> InNextDouble) : htn::SystemRandom(0), NextDouble(MoveTemp(InNextDouble)) {}

			double next_double() override { return NextDouble(); }

		private:
			TFunction<double()> NextDouble;
		};
	} // namespace
} // namespace UE::HtnGraph::Private

/** The core strategy, the engine draw function it may borrow, and the last error record. */
struct FHtnRandomStrategy::FImpl
{
	explicit FImpl(const int32 Seed) : Strategy(Seed) {}
	explicit FImpl(TFunction<double()> NextDouble) : Draws(std::in_place, MoveTemp(NextDouble)), Strategy(*Draws) {}

	std::optional<UE::HtnGraph::Private::FFunctionRandom> Draws;
	htn::RandomStrategy Strategy;
	htn::ErrorInfo Error;
};

FHtnRandomStrategy::FHtnRandomStrategy(const int32 Seed) : Impl(MakePimpl<FImpl>(Seed)) {}

FHtnRandomStrategy::FHtnRandomStrategy(TFunction<double()> NextDouble)
{
	checkf(static_cast<bool>(NextDouble), TEXT("FHtnRandomStrategy requires a bound draw function."));
	Impl = MakePimpl<FImpl>(MoveTemp(NextDouble));
}

FHtnRandomStrategy::FHtnRandomStrategy(FHtnRandomStrategy&& Other) = default;
FHtnRandomStrategy& FHtnRandomStrategy::operator=(FHtnRandomStrategy&& Other) = default;
FHtnRandomStrategy::~FHtnRandomStrategy() = default;

FHtnVoidResult FHtnRandomStrategy::OrderMethods(const FHtnNativeDomain& Domain, const int32 Compound, const TConstArrayView<int32> FeasibleMethods,
                                                const int32 Depth, const FHtnNativeWorldStateView& State, TArray<int32>& OutOrdered)
{
	using namespace UE::HtnGraph::Private;
	checkf(Impl.IsValid(), TEXT("The strategy was moved from."));
	FCallContext Context{&Domain.GetKeys()};
	return OrderWithCore(Impl->Strategy, Domain, Compound, FeasibleMethods, Depth, State, OutOrdered, Context, Impl->Error);
}

TConstArrayView<double> FHtnRandomStrategy::GetLastDraws() const
{
	checkf(Impl.IsValid(), TEXT("The strategy was moved from."));
	const std::span<const double> Draws = Impl->Strategy.last_draws();
	return TConstArrayView<double>(Draws.data(), static_cast<int32>(Draws.size()));
}
