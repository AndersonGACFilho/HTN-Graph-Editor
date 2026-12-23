#include "Events/HtnEventSubscriptionSet.h"

#include "Events/HtnEventState.h"

#include <utility>

FHtnEventSubscriptionSet::FHtnEventSubscriptionSet() = default;

FHtnEventSubscriptionSet::FHtnEventSubscriptionSet(FHtnEventSubscriptionSet&& Other) : Impl(MoveTemp(Other.Impl))
{
}

FHtnEventSubscriptionSet& FHtnEventSubscriptionSet::operator=(FHtnEventSubscriptionSet&& Other)
{
	if (this != &Other)
	{
		Reset();
		Impl = MoveTemp(Other.Impl);
	}
	return *this;
}

FHtnEventSubscriptionSet::~FHtnEventSubscriptionSet()
{
	Reset();
}

void FHtnEventSubscriptionSet::Add(FHtnEventSubscription&& Subscription)
{
	if (!Impl.IsValid())
	{
		Impl = MakePimpl<FImpl>();
	}
	if (Subscription.Impl.IsValid())
	{
		Impl->Native.add(std::move(Subscription.Impl->Native));
		Subscription.Impl.Reset();
	}
	else
	{
		Impl->Native.add(htn::EventSubscription());
	}
}

void FHtnEventSubscriptionSet::Reset()
{
	if (Impl.IsValid())
	{
		Impl->Native.reset();
	}
}

int32 FHtnEventSubscriptionSet::Num() const
{
	return Impl.IsValid() ? static_cast<int32>(Impl->Native.size()) : 0;
}
