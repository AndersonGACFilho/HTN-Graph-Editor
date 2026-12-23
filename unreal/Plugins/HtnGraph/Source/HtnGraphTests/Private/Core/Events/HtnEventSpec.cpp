#include "Async/Async.h"
#include "Containers/Array.h"
#include "Containers/UnrealString.h"
#include "Events/HtnEvent.h"
#include "Events/HtnEventSubscription.h"
#include "Events/HtnEventSubscriptionSet.h"
#include "HAL/PlatformProcess.h"
#include "Misc/AutomationTest.h"
#include "Templates/SharedPointer.h"
#include "Templates/UniquePtr.h"

#include <atomic>

// Mirrors HtnGraph.Tests.Events.HtnEventTests (#14) and native/tests/event_tests.cpp (#63). A C#
// token is an FHtnEventSubscription: Dispose is Reset() or the destructor, and a token the C# test
// drops stays subscribed there, so these tests keep the handle. Not applicable: a null handler
// (checkf), the two throwing-handler cases and the allocation case (checked by the native tests).
BEGIN_DEFINE_SPEC(FHtnEventSpec, "HtnGraph.Core.Event", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnEventSpec)

void FHtnEventSpec::Define()
{
	It(TEXT("HasSubscribers_NewEvent_IsFalse"), [this]()
	{
		const THtnEvent<int32> Event;

		TestFalse(TEXT("HasSubscribers"), Event.HasSubscribers());
	});

	It(TEXT("HasSubscribers_AfterSubscribe_IsTrue"), [this]()
	{
		THtnEvent<int32> Event;
		const FHtnEventSubscription Handle = Event.Subscribe([](const int32&)
		{
		});

		TestTrue(TEXT("HasSubscribers"), Event.HasSubscribers());
	});

	It(TEXT("HasSubscribers_AfterTokenDisposed_IsFalse"), [this]()
	{
		THtnEvent<int32> Event;
		FHtnEventSubscription Handle = Event.Subscribe([](const int32&)
		{
		});
		Handle.Reset();

		TestFalse(TEXT("HasSubscribers"), Event.HasSubscribers());
	});

	It(TEXT("Invoke_NoSubscribers_DoesNothing"), [this]()
	{
		const THtnEvent<int32> Event;
		Event.Invoke(1);

		TestFalse(TEXT("HasSubscribers"), Event.HasSubscribers());
	});

	It(TEXT("Invoke_ThreeHandlers_CallsInSubscriptionOrder"), [this]()
	{
		FString Calls;
		THtnEvent<int32> Event;
		const FHtnEventSubscription A = Event.Subscribe([&Calls](const int32&)
		{
			Calls += TEXT("a");
		});
		const FHtnEventSubscription B = Event.Subscribe([&Calls](const int32&)
		{
			Calls += TEXT("b");
		});
		const FHtnEventSubscription C = Event.Subscribe([&Calls](const int32&)
		{
			Calls += TEXT("c");
		});
		Event.Invoke(0);

		TestEqual(TEXT("Calls"), Calls, FString(TEXT("abc")));
	});

	It(TEXT("Invoke_Payload_ReachesHandler"), [this]()
	{
		int32 Received = 0;
		THtnEvent<int32> Event;
		const FHtnEventSubscription Handle = Event.Subscribe([&Received](const int32& Value)
		{
			Received = Value;
		});
		Event.Invoke(42);

		TestEqual(TEXT("Received"), Received, 42);
	});

	It(TEXT("Invoke_HandlerSubscribesAnother_NewHandlerNotCalledThisTime"), [this]()
	{
		int32 LateCalls = 0;
		TArray<FHtnEventSubscription> Late;
		THtnEvent<int32> Event;
		const FHtnEventSubscription Handle = Event.Subscribe([&](const int32&)
		{
			Late.Add(Event.Subscribe([&LateCalls](const int32&)
			{
				++LateCalls;
			}));
		});
		Event.Invoke(0);

		TestEqual(TEXT("LateCalls"), LateCalls, 0);
	});

	It(TEXT("Invoke_HandlerSubscribesAnother_NewHandlerCalledNextTime"), [this]()
	{
		int32 LateCalls = 0;
		FHtnEventSubscription Late;
		THtnEvent<int32> Event;
		const FHtnEventSubscription Handle = Event.Subscribe([&](const int32&)
		{
			if (!Late.IsActive())
			{
				Late = Event.Subscribe([&LateCalls](const int32&)
				{
					++LateCalls;
				});
			}
		});
		Event.Invoke(0);
		Event.Invoke(0);

		TestEqual(TEXT("LateCalls"), LateCalls, 1);
	});

	It(TEXT("Invoke_HandlerDisposesLaterHandler_LaterHandlerStillCalledThisTime"), [this]()
	{
		int32 LaterCalls = 0;
		FHtnEventSubscription Later;
		THtnEvent<int32> Event;
		const FHtnEventSubscription First = Event.Subscribe([&Later](const int32&)
		{
			Later.Reset();
		});
		Later = Event.Subscribe([&LaterCalls](const int32&)
		{
			++LaterCalls;
		});
		Event.Invoke(0);

		TestEqual(TEXT("LaterCalls"), LaterCalls, 1);
	});

	It(TEXT("Invoke_HandlerDisposesItself_NotCalledNextTime"), [this]()
	{
		int32 Calls = 0;
		FHtnEventSubscription Handle;
		THtnEvent<int32> Event;
		Handle = Event.Subscribe([&](const int32&)
		{
			++Calls;
			Handle.Reset();
		});
		Event.Invoke(0);
		Event.Invoke(0);

		TestEqual(TEXT("Calls"), Calls, 1);
	});

	It(TEXT("Invoke_SameDelegateSubscribedTwice_CalledTwice"), [this]()
	{
		int32 Calls = 0;
		const TFunction<void(const int32&)> Handler = [&Calls](const int32&)
		{
			++Calls;
		};
		THtnEvent<int32> Event;
		const FHtnEventSubscription First = Event.Subscribe(Handler);
		const FHtnEventSubscription Second = Event.Subscribe(Handler);
		Event.Invoke(0);

		TestEqual(TEXT("Calls"), Calls, 2);
	});

	It(TEXT("Reset_OneOfTwoSubscriptionsOfSameHandler_OtherStillCalled"), [this]()
	{
		int32 Calls = 0;
		const TFunction<void(const int32&)> Handler = [&Calls](const int32&)
		{
			++Calls;
		};
		THtnEvent<int32> Event;
		FHtnEventSubscription First = Event.Subscribe(Handler);
		const FHtnEventSubscription Second = Event.Subscribe(Handler);
		First.Reset();
		Event.Invoke(0);

		TestEqual(TEXT("Calls"), Calls, 1);
	});

	It(TEXT("Reset_Twice_DoesNothing"), [this]()
	{
		THtnEvent<int32> Event;
		FHtnEventSubscription Handle = Event.Subscribe([](const int32&)
		{
		});
		const FHtnEventSubscription Other = Event.Subscribe([](const int32&)
		{
		});
		Handle.Reset();
		Handle.Reset();

		TestTrue(TEXT("HasSubscribers"), Event.HasSubscribers());
	});

	It(TEXT("Destructor_ScopedHandle_RemovesSubscription"), [this]()
	{
		THtnEvent<int32> Event;
		{
			const FHtnEventSubscription Handle = Event.Subscribe([](const int32&)
			{
			});
		}

		TestFalse(TEXT("HasSubscribers"), Event.HasSubscribers());
	});

	It(TEXT("Invoke_ReentrantInvoke_NestedCallUsesCurrentSubscriptions"), [this]()
	{
		int32 LateCalls = 0;
		FHtnEventSubscription Late;
		THtnEvent<int32> Event;
		const FHtnEventSubscription Handle = Event.Subscribe([&](const int32& Depth)
		{
			if (Depth == 0)
			{
				Late = Event.Subscribe([&LateCalls](const int32&)
				{
					++LateCalls;
				});
				Event.Invoke(1);
			}
		});
		Event.Invoke(0);

		TestEqual(TEXT("LateCalls"), LateCalls, 1);
	});

	It(TEXT("Subscribe_TwoEvents_DoNotShareSubscribers"), [this]()
	{
		THtnEvent<int32> First;
		const FHtnEventSubscription Handle = First.Subscribe([](const int32&)
		{
		});
		const THtnEvent<int32> Second;

		TestFalse(TEXT("HasSubscribers"), Second.HasSubscribers());
	});

	It(TEXT("SubscribeAndDispose_ConcurrentThreads_KeepsConsistentCount"), [this]()
	{
		constexpr int32 ThreadCount = 4;
		constexpr int32 PerThread = 1000;
		std::atomic<int32> Calls{0};
		THtnEvent<int32> Event;
		TArray<TArray<FHtnEventSubscription>> Kept;
		Kept.SetNum(ThreadCount);
		TArray<TFuture<void>> Threads;
		for (int32 Thread = 0; Thread < ThreadCount; ++Thread)
		{
			TArray<FHtnEventSubscription>& Mine = Kept[Thread];
			Threads.Add(Async(EAsyncExecution::Thread, [&Event, &Calls, &Mine]()
			{
				for (int32 Index = 0; Index < PerThread; ++Index)
				{
					FHtnEventSubscription Handle = Event.Subscribe([&Calls](const int32&)
					{
						Calls.fetch_add(1);
					});
					if (Index % 2 != 0)
					{
						Mine.Add(MoveTemp(Handle));
					}
				}
			}));
		}
		for (TFuture<void>& Thread : Threads)
		{
			Thread.Wait();
		}
		Event.Invoke(0);

		TestEqual(TEXT("Calls"), Calls.load(), ThreadCount * PerThread / 2);
	});

	It(TEXT("Invoke_ResubscribedHandler_RunsLast"), [this]()
	{
		FString Calls;
		THtnEvent<int32> Event;
		FHtnEventSubscription A = Event.Subscribe([&Calls](const int32&)
		{
			Calls += TEXT("a");
		});
		const FHtnEventSubscription B = Event.Subscribe([&Calls](const int32&)
		{
			Calls += TEXT("b");
		});
		const FHtnEventSubscription C = Event.Subscribe([&Calls](const int32&)
		{
			Calls += TEXT("c");
		});
		A.Reset();
		A = Event.Subscribe([&Calls](const int32&)
		{
			Calls += TEXT("a");
		});
		Event.Invoke(0);

		TestEqual(TEXT("Calls"), Calls, FString(TEXT("bca")));
	});

	It(TEXT("Reset_RemovedSubscription_ReleasesHandler"), [this]()
	{
		const TSharedRef<int32> Captured = MakeShared<int32>(0);
		THtnEvent<int32> Event;
		FHtnEventSubscription Handle = Event.Subscribe([Captured](const int32&)
		{
			++*Captured;
		});
		Handle.Reset();

		TestEqual(TEXT("References"), Captured.GetSharedReferenceCount(), 1);
	});

	It(TEXT("Reset_AfterEventDestroyed_DoesNothing"), [this]()
	{
		TUniquePtr<THtnEvent<int32>> Destroyed = MakeUnique<THtnEvent<int32>>();
		THtnEvent<int32> Kept;
		FHtnEventSubscription Orphan = Destroyed->Subscribe([](const int32&)
		{
		});
		const FHtnEventSubscription Live = Kept.Subscribe([](const int32&)
		{
		});
		Destroyed.Reset();
		Orphan.Reset();

		TestTrue(TEXT("HasSubscribers"), Kept.HasSubscribers());
	});

	It(TEXT("HandleOutlivesEvent_ResetDoesNotCrash"), [this]()
	{
		TUniquePtr<THtnEvent<int32>> Event = MakeUnique<THtnEvent<int32>>();
		TUniquePtr<FHtnEventSubscription> Handle = MakeUnique<FHtnEventSubscription>(Event->Subscribe([](const int32&)
		{
		}));
		Event.Reset();
		const bool bActive = Handle->IsActive();
		Handle->Reset();
		Handle.Reset();

		TestFalse(TEXT("IsActive"), bActive);
	});

	It(TEXT("MoveAssign_ActiveHandle_ResetsPreviousSubscription"), [this]()
	{
		int32 FirstCalls = 0;
		THtnEvent<int32> Event;
		FHtnEventSubscription Handle = Event.Subscribe([&FirstCalls](const int32&)
		{
			++FirstCalls;
		});
		Handle = Event.Subscribe([](const int32&)
		{
		});
		Event.Invoke(0);

		TestEqual(TEXT("FirstCalls"), FirstCalls, 0);
	});

	It(TEXT("MoveConstruct_ActiveHandle_SourceIsEmpty"), [this]()
	{
		THtnEvent<int32> Event;
		FHtnEventSubscription Source = Event.Subscribe([](const int32&)
		{
		});
		const FHtnEventSubscription Target(MoveTemp(Source));

		TestTrue(TEXT("Source empty, target active"), !Source.IsActive() && Target.IsActive());
	});

	It(TEXT("SubscriptionSet_Reset_RemovesAll"), [this]()
	{
		THtnEvent<int32> First;
		THtnEvent<int32> Second;
		FHtnEventSubscriptionSet Set;
		Set.Add(First.Subscribe([](const int32&)
		{
		}));
		Set.Add(Second.Subscribe([](const int32&)
		{
		}));
		Set.Add(Second.Subscribe([](const int32&)
		{
		}));
		Set.Reset();

		TestTrue(TEXT("Every subscription removed"), !First.HasSubscribers() && !Second.HasSubscribers() && Set.Num() == 0);
	});

	It(TEXT("SubscriptionSet_Destructor_RemovesAll"), [this]()
	{
		THtnEvent<int32> First;
		THtnEvent<int32> Second;
		{
			FHtnEventSubscriptionSet Set;
			Set.Add(First.Subscribe([](const int32&)
			{
			}));
			Set.Add(Second.Subscribe([](const int32&)
			{
			}));
		}

		TestTrue(TEXT("Every subscription removed"), !First.HasSubscribers() && !Second.HasSubscribers());
	});

	It(TEXT("ResetDuringEventDestruction_ConcurrentThreads_DoesNotCrash"), [this]()
	{
		constexpr int32 Iterations = 10000;
		std::atomic<int32> Ready{0};
		std::atomic<int32> Done{0};
		TUniquePtr<THtnEvent<int32>> Event;
		FHtnEventSubscription Handle;
		TFuture<void> Worker = Async(EAsyncExecution::Thread, [&Ready, &Done, &Handle]()
		{
			for (int32 Iteration = 1; Iteration <= Iterations; ++Iteration)
			{
				while (Ready.load(std::memory_order_acquire) != Iteration)
				{
					FPlatformProcess::Yield();
				}
				Handle.Reset();
				Done.store(Iteration, std::memory_order_release);
			}
		});
		for (int32 Iteration = 1; Iteration <= Iterations; ++Iteration)
		{
			Event = MakeUnique<THtnEvent<int32>>();
			Handle = Event->Subscribe([](const int32&)
			{
			});
			Ready.store(Iteration, std::memory_order_release);
			Event.Reset();
			while (Done.load(std::memory_order_acquire) != Iteration)
			{
				FPlatformProcess::Yield();
			}
		}
		Worker.Wait();

		TestTrue(TEXT("Every iteration reset and no handle active"), Done.load() == Iterations && !Handle.IsActive());
	});
}
