#include "Events/HtnEvent.h"

#include "Events/HtnEventState.h"

#include <functional>
#include <utility>

namespace UE::HtnGraph::Private
{
	FErasedEvent::FErasedEvent() : Impl(MakePimpl<FImpl>())
	{
	}

	FErasedEvent::~FErasedEvent() = default;

	bool FErasedEvent::HasSubscribers() const
	{
		return Impl->Native.has_subscribers();
	}

	FHtnEventSubscription FErasedEvent::Subscribe(TFunction<void(const void*)> Handler)
	{
		checkf(Handler, TEXT("Subscribe requires a bound handler"));
		htn::EventSubscription Native = Impl->Native.subscribe(std::function<void(const void* const&)>(MoveTemp(Handler)));
		return FHtnEventSubscription(MakePimpl<FHtnEventSubscription::FImpl>(std::move(Native)));
	}

	void FErasedEvent::Invoke(const void* Payload) const
	{
		Impl->Native.invoke(Payload);
	}
} // namespace UE::HtnGraph::Private
