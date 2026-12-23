// Port of HtnGraph.Tests.Events.HtnEventTests (#14) to htn::Event (#63). A C# token is an
// htn::EventSubscription: Dispose is reset() or the destructor, and a token the C# test drops
// stays subscribed there, so these tests keep the handle. Left out, C#-only: a null handler
// (ArgumentNullException; an empty handler is an assert) and the two throwing-handler cases (#14
// rule 3 has no counterpart). The Unreal spec renames Dispose_Twice_DoesNothing,
// Dispose_OneOfTwoSubscriptionsOfSameDelegate_OtherStillCalled and
// Dispose_InsideUsingWhenBodyThrows_RemovesSubscription (Reset_Twice_DoesNothing, ...); the cases
// after the C# ones are the Unreal-specific ones of #63 and two of its acceptance criteria.
// Invoke_ThreeSubscribers_DoesNotAllocate counts operator new.
#include <atomic>
#include <barrier>
#include <memory>
#include <stdexcept>
#include <string>
#include <thread>
#include <utility>
#include <vector>

#include "allocation_counter.hpp"
#include "htn/events.hpp"
#include "test_framework.hpp"

using htn::Event;
using htn::EventSubscription;
using htn::EventSubscriptionSet;

HTN_TEST(HasSubscribers_NewEvent_IsFalse) {
    const Event<int> event;
    HTN_CHECK(!event.has_subscribers());
}

HTN_TEST(HasSubscribers_AfterSubscribe_IsTrue) {
    Event<int> event;
    const EventSubscription handle = event.subscribe([](int) {});
    HTN_CHECK(event.has_subscribers());
}

HTN_TEST(HasSubscribers_AfterTokenDisposed_IsFalse) {
    Event<int> event;
    EventSubscription handle = event.subscribe([](int) {});
    handle.reset();
    HTN_CHECK(!event.has_subscribers());
}

HTN_TEST(Invoke_NoSubscribers_DoesNothing) {
    const Event<int> event;
    event.invoke(1);
    HTN_CHECK(!event.has_subscribers());
}

HTN_TEST(Invoke_ThreeHandlers_CallsInSubscriptionOrder) {
    std::string calls;
    Event<int> event;
    const EventSubscription a = event.subscribe([&calls](int) { calls += 'a'; });
    const EventSubscription b = event.subscribe([&calls](int) { calls += 'b'; });
    const EventSubscription c = event.subscribe([&calls](int) { calls += 'c'; });
    event.invoke(0);
    HTN_CHECK(calls == "abc");
}

HTN_TEST(Invoke_Payload_ReachesHandler) {
    int received = 0;
    Event<int> event;
    const EventSubscription handle = event.subscribe([&received](int value) { received = value; });
    event.invoke(42);
    HTN_CHECK(received == 42);
}

HTN_TEST(Invoke_HandlerSubscribesAnother_NewHandlerNotCalledThisTime) {
    int late_calls = 0;
    std::vector<EventSubscription> late;
    Event<int> event;
    const EventSubscription handle =
        event.subscribe([&](int) { late.push_back(event.subscribe([&late_calls](int) { ++late_calls; })); });
    event.invoke(0);
    HTN_CHECK(late_calls == 0);
}

HTN_TEST(Invoke_HandlerSubscribesAnother_NewHandlerCalledNextTime) {
    int late_calls = 0;
    EventSubscription late;
    Event<int> event;
    const EventSubscription handle = event.subscribe([&](int) {
        if (!late.is_active()) {
            late = event.subscribe([&late_calls](int) { ++late_calls; });
        }
    });
    event.invoke(0);
    event.invoke(0);
    HTN_CHECK(late_calls == 1);
}

HTN_TEST(Invoke_HandlerDisposesLaterHandler_LaterHandlerStillCalledThisTime) {
    int later_calls = 0;
    EventSubscription later;
    Event<int> event;
    const EventSubscription first = event.subscribe([&later](int) { later.reset(); });
    later = event.subscribe([&later_calls](int) { ++later_calls; });
    event.invoke(0);
    HTN_CHECK(later_calls == 1);
}

HTN_TEST(Invoke_HandlerDisposesItself_NotCalledNextTime) {
    int calls = 0;
    EventSubscription handle;
    Event<int> event;
    handle = event.subscribe([&](int) {
        ++calls;
        handle.reset();
    });
    event.invoke(0);
    event.invoke(0);
    HTN_CHECK(calls == 1);
}

HTN_TEST(Invoke_SameDelegateSubscribedTwice_CalledTwice) {
    int calls = 0;
    const Event<int>::Handler handler = [&calls](int) { ++calls; };
    Event<int> event;
    const EventSubscription first = event.subscribe(handler);
    const EventSubscription second = event.subscribe(handler);
    event.invoke(0);
    HTN_CHECK(calls == 2);
}

HTN_TEST(Dispose_OneOfTwoSubscriptionsOfSameDelegate_OtherStillCalled) {
    int calls = 0;
    const Event<int>::Handler handler = [&calls](int) { ++calls; };
    Event<int> event;
    EventSubscription first = event.subscribe(handler);
    const EventSubscription second = event.subscribe(handler);
    first.reset();
    event.invoke(0);
    HTN_CHECK(calls == 1);
}

HTN_TEST(Dispose_Twice_DoesNothing) {
    Event<int> event;
    EventSubscription handle = event.subscribe([](int) {});
    const EventSubscription other = event.subscribe([](int) {});
    handle.reset();
    handle.reset();
    HTN_CHECK(event.has_subscribers());
}

HTN_TEST(Dispose_InsideUsingWhenBodyThrows_RemovesSubscription) {
    Event<int> event;
#if defined(__cpp_exceptions)
    try {
        const EventSubscription handle = event.subscribe([](int) {});
        throw std::runtime_error("boom");
    } catch (const std::runtime_error&) {
    }
#else
    {
        const EventSubscription handle = event.subscribe([](int) {});
    }
#endif
    HTN_CHECK(!event.has_subscribers());
}

HTN_TEST(Invoke_ReentrantInvoke_NestedCallUsesCurrentSubscriptions) {
    int late_calls = 0;
    EventSubscription late;
    Event<int> event;
    const EventSubscription handle = event.subscribe([&](int depth) {
        if (depth == 0) {
            late = event.subscribe([&late_calls](int) { ++late_calls; });
            event.invoke(1);
        }
    });
    event.invoke(0);
    HTN_CHECK(late_calls == 1);
}

HTN_TEST(Invoke_ThreeSubscribers_DoesNotAllocate) {
    int sum = 0;
    Event<int> event;
    const EventSubscription a = event.subscribe([&sum](int value) { sum += value; });
    const EventSubscription b = event.subscribe([&sum](int value) { sum -= value; });
    const EventSubscription c = event.subscribe([&sum](int value) { sum += value; });
    event.invoke(1);
    const int64_t before = htn_test::allocation_count();
    event.invoke(1);
    HTN_CHECK(htn_test::allocation_count() == before);
}

HTN_TEST(Subscribe_TwoEvents_DoNotShareSubscribers) {
    Event<int> first;
    const EventSubscription handle = first.subscribe([](int) {});
    const Event<int> second;
    HTN_CHECK(!second.has_subscribers());
}

HTN_TEST(SubscribeAndDispose_ConcurrentThreads_KeepsConsistentCount) {
    constexpr int thread_count = 4;
    constexpr int per_thread = 1000;
    std::atomic<int> calls{0};
    Event<int> event;
    std::vector<std::vector<EventSubscription>> kept(thread_count);
    std::vector<std::thread> threads;
    for (int t = 0; t < thread_count; ++t) {
        threads.emplace_back([&event, &calls, &kept, t] {
            for (int i = 0; i < per_thread; ++i) {
                EventSubscription handle = event.subscribe([&calls](int) { calls.fetch_add(1); });
                if (i % 2 != 0) {
                    kept[static_cast<std::size_t>(t)].push_back(std::move(handle));
                }
            }
        });
    }
    for (std::thread& thread : threads) {
        thread.join();
    }
    event.invoke(0);
    HTN_CHECK(calls.load() == thread_count * per_thread / 2);
}

HTN_TEST(Invoke_ResubscribedHandler_RunsLast) {
    std::string calls;
    Event<int> event;
    EventSubscription a = event.subscribe([&calls](int) { calls += 'a'; });
    const EventSubscription b = event.subscribe([&calls](int) { calls += 'b'; });
    const EventSubscription c = event.subscribe([&calls](int) { calls += 'c'; });
    a.reset();
    a = event.subscribe([&calls](int) { calls += 'a'; });
    event.invoke(0);
    HTN_CHECK(calls == "bca");
}

HTN_TEST(Reset_RemovedSubscription_ReleasesHandler) {
    const auto captured = std::make_shared<int>(0);
    Event<int> event;
    EventSubscription handle = event.subscribe([captured](int) { ++*captured; });
    handle.reset();
    HTN_CHECK(captured.use_count() == 1);
}

HTN_TEST(Reset_AfterEventDestroyed_DoesNothing) {
    auto destroyed = std::make_unique<Event<int>>();
    Event<int> kept;
    EventSubscription orphan = destroyed->subscribe([](int) {});
    const EventSubscription live = kept.subscribe([](int) {});
    destroyed.reset();
    orphan.reset();
    HTN_CHECK(kept.has_subscribers());
}

HTN_TEST(HandleOutlivesEvent_ResetDoesNotCrash) {
    auto event = std::make_unique<Event<int>>();
    auto handle = std::make_unique<EventSubscription>(event->subscribe([](int) {}));
    event.reset();
    const bool active = handle->is_active();
    handle->reset();
    handle.reset();
    HTN_CHECK(!active);
}

HTN_TEST(MoveAssign_ActiveHandle_ResetsPreviousSubscription) {
    int first_calls = 0;
    Event<int> event;
    EventSubscription handle = event.subscribe([&first_calls](int) { ++first_calls; });
    handle = event.subscribe([](int) {});
    event.invoke(0);
    HTN_CHECK(first_calls == 0);
}

HTN_TEST(MoveConstruct_ActiveHandle_SourceIsEmpty) {
    Event<int> event;
    EventSubscription source = event.subscribe([](int) {});
    const EventSubscription target(std::move(source));
    HTN_CHECK(!source.is_active() && target.is_active());
}

HTN_TEST(SubscriptionSet_Reset_RemovesAll) {
    Event<int> first;
    Event<int> second;
    EventSubscriptionSet set;
    set.add(first.subscribe([](int) {}));
    set.add(second.subscribe([](int) {}));
    set.add(second.subscribe([](int) {}));
    set.reset();
    HTN_CHECK(!first.has_subscribers() && !second.has_subscribers() && set.size() == 0);
}

HTN_TEST(SubscriptionSet_Destructor_RemovesAll) {
    Event<int> first;
    Event<int> second;
    {
        EventSubscriptionSet set;
        set.add(first.subscribe([](int) {}));
        set.add(second.subscribe([](int) {}));
    }
    HTN_CHECK(!first.has_subscribers() && !second.has_subscribers());
}

HTN_TEST(ResetDuringEventDestruction_ConcurrentThreads_DoesNotCrash) {
    constexpr int iterations = 10000;
    std::barrier<> sync(2);
    std::unique_ptr<Event<int>> event;
    EventSubscription handle;
    int resets = 0;
    std::thread worker([&] {
        for (int i = 0; i < iterations; ++i) {
            sync.arrive_and_wait();
            handle.reset();
            ++resets;
            sync.arrive_and_wait();
        }
    });
    for (int i = 0; i < iterations; ++i) {
        event = std::make_unique<Event<int>>();
        handle = event->subscribe([](int) {});
        sync.arrive_and_wait();
        event.reset();
        sync.arrive_and_wait();
    }
    worker.join();
    HTN_CHECK(resets == iterations && !handle.is_active());
}
