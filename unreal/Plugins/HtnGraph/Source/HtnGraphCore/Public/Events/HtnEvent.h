#pragma once

#include "CoreTypes.h"
#include "Events/HtnEventSubscription.h"
#include "Misc/AssertionMacros.h"
#include "Templates/Function.h"
#include "Templates/PimplPtr.h"
#include "Templates/UnrealTemplate.h"

namespace UE::HtnGraph::Private
{
	/**
	 * The native core's event behind every THtnEvent, with the payload passed as an untyped pointer,
	 * so this part is not a template and no core header reaches the public headers.
	 */
	class HTNGRAPHCORE_API FErasedEvent
	{
	public:
		FErasedEvent();
		FErasedEvent(const FErasedEvent&) = delete;
		FErasedEvent& operator=(const FErasedEvent&) = delete;
		~FErasedEvent();

		/** Whether at least one subscription is active. */
		bool HasSubscribers() const;
		/** Adds a bound handler after the existing subscriptions. */
		FHtnEventSubscription Subscribe(TFunction<void(const void*)> Handler);
		/** Calls every handler subscribed when the call starts, in subscription order. */
		void Invoke(const void* Payload) const;

	private:
		struct FImpl;

		TPimplPtr<FImpl> Impl;
	};
} // namespace UE::HtnGraph::Private

/**
 * Multicast event with ordered invocation and RAII subscriptions (C# HtnEvent<T>), over the native
 * core's htn::Event. One instance per publisher, never static. Invoke calls the handlers subscribed
 * when it starts, in subscription order, on the calling thread, and allocates nothing; subscribing
 * or resetting during an invocation affects the next one only. Subscribe and handle resets may run
 * on any thread.
 */
template <typename PayloadType>
class THtnEvent
{
public:
	/** An event with no subscriber. */
	THtnEvent() = default;
	THtnEvent(const THtnEvent&) = delete;
	THtnEvent& operator=(const THtnEvent&) = delete;
	~THtnEvent() = default;

	/** Whether at least one subscription is active; publishers check it before building a payload. */
	bool HasSubscribers() const
	{
		return Erased.HasSubscribers();
	}

	/** Adds a handler; keep the returned handle for as long as the subscription must live. */
	[[nodiscard]] FHtnEventSubscription Subscribe(TFunction<void(const PayloadType&)> Handler)
	{
		checkf(Handler, TEXT("Subscribe requires a bound handler"));
		if (!Handler)
		{
			return FHtnEventSubscription();
		}
		return Erased.Subscribe([Handler = MoveTemp(Handler)](const void* Payload)
		{
			Handler(*static_cast<const PayloadType*>(Payload));
		});
	}

	/** Calls every handler subscribed when the call starts, in subscription order. */
	void Invoke(const PayloadType& Payload) const
	{
		Erased.Invoke(&Payload);
	}

private:
	UE::HtnGraph::Private::FErasedEvent Erased;
};
