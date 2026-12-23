#pragma once

#include "Events/HtnEvent.h"
#include "Events/HtnEventSubscription.h"
#include "Events/HtnEventSubscriptionSet.h"

#include "Native/HtnNativeCore.h"

#include <utility>

// The native types behind the event wrappers. The core's handles hold a weak reference to the
// event's state (the type-erased htn::detail::EventSource), so destruction order between events
// and handles does not matter.

/** The core's handle of one subscription. */
struct FHtnEventSubscription::FImpl
{
	explicit FImpl(htn::EventSubscription&& InNative) : Native(std::move(InNative)) {}

	htn::EventSubscription Native;
};

/** The core's set of handles. */
struct FHtnEventSubscriptionSet::FImpl
{
	htn::EventSubscriptionSet Native;
};

/** The core's event; payloads are untyped pointers to the THtnEvent's payload. */
struct UE::HtnGraph::Private::FErasedEvent::FImpl
{
	htn::Event<const void*> Native;
};
