#pragma once

#include "CoreTypes.h"
#include "Events/HtnEventSubscription.h"
#include "Templates/PimplPtr.h"

/**
 * Owns several subscriptions and resets them together (for objects that listen to many events).
 * Wraps the native core's htn::EventSubscriptionSet. Move-only, single owner.
 */
class HTNGRAPHCORE_API FHtnEventSubscriptionSet
{
public:
	/** An empty set. */
	FHtnEventSubscriptionSet();
	/** Takes the subscriptions of Other, which becomes empty. */
	FHtnEventSubscriptionSet(FHtnEventSubscriptionSet&& Other);
	/** Resets this set first, then takes the subscriptions of Other, which becomes empty. */
	FHtnEventSubscriptionSet& operator=(FHtnEventSubscriptionSet&& Other);
	FHtnEventSubscriptionSet(const FHtnEventSubscriptionSet&) = delete;
	FHtnEventSubscriptionSet& operator=(const FHtnEventSubscriptionSet&) = delete;
	/** Reset(). */
	~FHtnEventSubscriptionSet();

	/** Takes Subscription, which becomes empty. */
	void Add(FHtnEventSubscription&& Subscription);
	/** Resets every subscription, newest first, and empties the set. */
	void Reset();
	/** Number of handles held. */
	int32 Num() const;

private:
	struct FImpl;

	TPimplPtr<FImpl> Impl;
};
