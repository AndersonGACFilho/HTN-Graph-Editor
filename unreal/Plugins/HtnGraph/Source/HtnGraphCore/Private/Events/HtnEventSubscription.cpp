#include "Events/HtnEventSubscription.h"

#include "Events/HtnEventState.h"

FHtnEventSubscription::FHtnEventSubscription() = default;

FHtnEventSubscription::FHtnEventSubscription(TPimplPtr<FImpl> InImpl) : Impl(MoveTemp(InImpl))
{
}

FHtnEventSubscription::FHtnEventSubscription(FHtnEventSubscription&& Other) : Impl(MoveTemp(Other.Impl))
{
}

FHtnEventSubscription& FHtnEventSubscription::operator=(FHtnEventSubscription&& Other)
{
	if (this != &Other)
	{
		Reset();
		Impl = MoveTemp(Other.Impl);
	}
	return *this;
}

FHtnEventSubscription::~FHtnEventSubscription()
{
	Reset();
}

bool FHtnEventSubscription::IsActive() const
{
	return Impl.IsValid() && Impl->Native.is_active();
}

void FHtnEventSubscription::Reset()
{
	if (Impl.IsValid())
	{
		Impl->Native.reset();
		Impl.Reset();
	}
}
