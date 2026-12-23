// Typed events with scoped subscriptions (C# HtnEvent<T>, #14): ordered invocation over a
// copy-on-write snapshot, RAII subscription handles that may outlive their event, and a set of
// handles reset together. Header-only, standard C++ only.
#pragma once

#include <atomic>
#include <cassert>
#include <cstddef>
#include <cstdint>
#include <functional>
#include <memory>
#include <mutex>
#include <utility>
#include <vector>

namespace htn {

namespace detail {

/**
 * What a subscription handle sees of its event's state: removal by entry id. Not a template, so
 * handles of events of every payload type are one type.
 */
class EventSource {
public:
    virtual ~EventSource() = default;

    /** Removes the entry `id`; a no-op when it is already gone. */
    virtual void remove(uint64_t id) = 0;
};

}  // namespace detail

template <typename Payload>
class Event;

/**
 * RAII handle of one subscription: destroying or resetting it removes exactly that subscription.
 * It holds a weak reference to the event's state and the entry id, so it may outlive its event
 * (resetting it then does nothing) and it never holds the handler. Move-only, single owner.
 */
class EventSubscription {
public:
    /** An empty handle. */
    EventSubscription() = default;

    /** Takes the subscription of `other`, which becomes empty. */
    EventSubscription(EventSubscription&& other) noexcept
        : source_(std::move(other.source_)), id_(std::exchange(other.id_, 0)) {
        other.source_.reset();
    }

    /** Resets this handle first, then takes the subscription of `other`, which becomes empty. */
    EventSubscription& operator=(EventSubscription&& other) noexcept {
        if (this != &other) {
            reset();
            source_ = std::move(other.source_);
            other.source_.reset();
            id_ = std::exchange(other.id_, 0);
        }
        return *this;
    }

    EventSubscription(const EventSubscription&) = delete;
    EventSubscription& operator=(const EventSubscription&) = delete;

    /** Resets the handle. */
    ~EventSubscription() { reset(); }

    /** True while the handle refers to a subscription of an event that still exists. */
    bool is_active() const { return id_ != 0 && !source_.expired(); }

    /**
     * Removes exactly this subscription and empties the handle; a no-op when the handle is empty or
     * the event was destroyed (also when it is being destroyed on another thread).
     */
    void reset() {
        const uint64_t id = std::exchange(id_, 0);
        std::weak_ptr<detail::EventSource> source = std::move(source_);
        source_.reset();
        if (id == 0) {
            return;
        }
        if (const std::shared_ptr<detail::EventSource> alive = source.lock()) {
            alive->remove(id);
        }
    }

private:
    template <typename Payload>
    friend class Event;

    EventSubscription(std::weak_ptr<detail::EventSource> source, uint64_t id) : source_(std::move(source)), id_(id) {}

    std::weak_ptr<detail::EventSource> source_;
    uint64_t id_ = 0;
};

/**
 * Owns several subscriptions and resets them together, newest first (for objects that listen to
 * many events). Move-only, single owner.
 */
class EventSubscriptionSet {
public:
    /** An empty set. */
    EventSubscriptionSet() = default;

    /** Takes the subscriptions of `other`, which becomes empty. */
    EventSubscriptionSet(EventSubscriptionSet&& other) noexcept : subscriptions_(std::move(other.subscriptions_)) {
        other.subscriptions_.clear();
    }

    /** Resets this set first, then takes the subscriptions of `other`, which becomes empty. */
    EventSubscriptionSet& operator=(EventSubscriptionSet&& other) noexcept {
        if (this != &other) {
            reset();
            subscriptions_ = std::move(other.subscriptions_);
            other.subscriptions_.clear();
        }
        return *this;
    }

    EventSubscriptionSet(const EventSubscriptionSet&) = delete;
    EventSubscriptionSet& operator=(const EventSubscriptionSet&) = delete;

    /** Resets every subscription. */
    ~EventSubscriptionSet() { reset(); }

    /** Takes `subscription`, which becomes empty. */
    void add(EventSubscription&& subscription) { subscriptions_.push_back(std::move(subscription)); }

    /** Resets every subscription, newest first, and empties the set. */
    void reset() {
        while (!subscriptions_.empty()) {
            EventSubscription last = std::move(subscriptions_.back());
            subscriptions_.pop_back();
            last.reset();
        }
    }

    /** Number of handles held. */
    std::size_t size() const { return subscriptions_.size(); }

private:
    std::vector<EventSubscription> subscriptions_;
};

/**
 * Multicast event with ordered invocation and RAII subscriptions; an instance member of its
 * publisher, never static. Subscribing and removing take a mutex and replace the snapshot of the
 * entries (copy-on-write); invoking only copies the snapshot pointer under the mutex, then calls
 * the snapshot's handlers in subscription order on the calling thread, so it allocates nothing and
 * changes made during an invocation affect the next one only. Not copyable or movable: handles
 * refer to the event's state, which the event owns.
 */
template <typename Payload>
class Event {
public:
    /** A handler; called with the payload by const reference. */
    using Handler = std::function<void(const Payload&)>;

    /** An event with no subscriber. */
    Event() : state_(std::make_shared<State>()) {}

    Event(const Event&) = delete;
    Event& operator=(const Event&) = delete;
    Event(Event&&) = delete;
    Event& operator=(Event&&) = delete;
    ~Event() = default;

    /** True when at least one subscription is active; publishers check it before building a payload. */
    bool has_subscribers() const { return state_->count() > 0; }

    /**
     * Adds `handler` after the existing subscriptions; the returned handle removes exactly this
     * subscription when reset or destroyed, so keep it for as long as the subscription must live.
     * `handler` must be callable (adapters report an empty one as an invalid argument; an empty
     * one adds nothing and returns an empty handle).
     */
    [[nodiscard]] EventSubscription subscribe(Handler handler) {
        assert(handler && "Event::subscribe requires a callable handler");
        if (!handler) {
            return EventSubscription();
        }
        const uint64_t id = state_->add(std::make_shared<const Handler>(std::move(handler)));
        return EventSubscription(std::weak_ptr<detail::EventSource>(state_), id);
    }

    /** Calls every handler subscribed when the call starts, in subscription order; nothing when none. */
    void invoke(const Payload& payload) const {
        const std::shared_ptr<const Entries> entries = state_->snapshot();
        if (entries == nullptr) {
            return;
        }
        for (const Entry& entry : *entries) {
            (*entry.handler)(payload);
        }
    }

private:
    // One handler object per subscription, shared by the snapshots that contain it, so a snapshot
    // copy never copies a handler (a stateful callable keeps one state).
    struct Entry {
        uint64_t id;
        std::shared_ptr<const Handler> handler;
    };

    using Entries = std::vector<Entry>;

    class State final : public detail::EventSource {
    public:
        uint64_t add(std::shared_ptr<const Handler> handler) {
            std::shared_ptr<const Entries> previous;
            uint64_t id = 0;
            {
                const std::lock_guard<std::mutex> lock(mutex_);
                const std::size_t size = entries_ == nullptr ? 0 : entries_->size();
                auto next = std::make_shared<Entries>();
                next->reserve(size + 1);
                if (entries_ != nullptr) {
                    next->insert(next->end(), entries_->begin(), entries_->end());
                }
                id = next_id_++;
                next->push_back(Entry{id, std::move(handler)});
                count_.store(next->size(), std::memory_order_release);
                previous = std::exchange(entries_, std::move(next));
            }
            // The previous snapshot is released outside the lock.
            return id;
        }

        void remove(uint64_t id) override {
            std::shared_ptr<const Entries> previous;
            {
                const std::lock_guard<std::mutex> lock(mutex_);
                if (entries_ == nullptr) {
                    return;
                }
                std::size_t index = 0;
                while (index < entries_->size() && (*entries_)[index].id != id) {
                    ++index;
                }
                if (index == entries_->size()) {
                    return;
                }
                std::shared_ptr<const Entries> next;
                if (entries_->size() > 1) {
                    auto remaining = std::make_shared<Entries>();
                    remaining->reserve(entries_->size() - 1);
                    for (std::size_t i = 0; i < entries_->size(); ++i) {
                        if (i != index) {
                            remaining->push_back((*entries_)[i]);
                        }
                    }
                    next = std::move(remaining);
                }
                count_.store(next == nullptr ? 0 : next->size(), std::memory_order_release);
                previous = std::exchange(entries_, std::move(next));
            }
            // The previous snapshot, and with it a removed handler no invocation still runs, is
            // released outside the lock, so a handler's destructor may subscribe or remove.
        }

        std::shared_ptr<const Entries> snapshot() const {
            const std::lock_guard<std::mutex> lock(mutex_);
            return entries_;
        }

        std::size_t count() const { return count_.load(std::memory_order_acquire); }

    private:
        mutable std::mutex mutex_;
        // Null when there is no subscription; ids start at 1 (0 is the empty handle), never reused.
        std::shared_ptr<const Entries> entries_;
        uint64_t next_id_ = 1;
        std::atomic<std::size_t> count_{0};
    };

    std::shared_ptr<State> state_;
};

}  // namespace htn
