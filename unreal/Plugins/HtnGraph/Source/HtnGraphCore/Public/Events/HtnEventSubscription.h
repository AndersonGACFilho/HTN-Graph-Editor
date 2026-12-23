#pragma once

#include "CoreTypes.h"
#include "Templates/PimplPtr.h"

class FHtnEventSubscriptionSet;

namespace UE::HtnGraph::Private
{
	class FErasedEvent;
}

/**
 * RAII handle of one subscription of a THtnEvent; destroying or resetting it removes exactly that
 * subscription. It may outlive its event (resetting it then does nothing) and never holds the
 * handler. Wraps the native core's htn::EventSubscription. Move-only, single owner.
 */
class HTNGRAPHCORE_API FHtnEventSubscription
{
public:
	/** An empty handle. */
	FHtnEventSubscription();
	/** Takes the subscription of Other, which becomes empty. */
	FHtnEventSubscription(FHtnEventSubscription&& Other);
	/** Resets this handle first, then takes the subscription of Other, which becomes empty. */
	FHtnEventSubscription& operator=(FHtnEventSubscription&& Other);
	FHtnEventSubscription(const FHtnEventSubscription&) = delete;
	FHtnEventSubscription& operator=(const FHtnEventSubscription&) = delete;
	/** Reset(). */
	~FHtnEventSubscription();

	/** Whether the handle still refers to an active subscription (of an event that still exists). */
	bool IsActive() const;
	/** Removes exactly this subscription; no-op when empty, already removed or the event is gone. */
	void Reset();

private:
	friend class FHtnEventSubscriptionSet;
	friend class UE::HtnGraph::Private::FErasedEvent;
	struct FImpl;

	explicit FHtnEventSubscription(TPimplPtr<FImpl> InImpl);

	TPimplPtr<FImpl> Impl;
};
