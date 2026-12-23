# Events

## Scope

The single event primitive of the core: a multicast event with disposable, scoped subscriptions
that the debugger, the profiler, the log and shared facts are built on (#14), in the C# core and in
the native core with its Unreal wrapper (#63, engine notes below). The planner's and the agent's own
events are defined by #18 and #22; the native planner publishes its events, and the C ABI exposes
them, with #65.

## Concepts

- **Event**: an instance member of its publisher (planner, agent, world) that calls its handlers
  with a payload; never static, so two worlds in one process never share subscribers.
- **Subscription token**: what subscribing returns; disposing it removes exactly that
  subscription. A scope (`using`) subscribes for its duration, the form of the spec's
  `with event.subscribed(handler):`.

## Behavior

1. Invoking calls the handlers in subscription order (spec: "Handlers are invoked in subscription
   order").
2. An invocation uses the subscriptions as they were when it started: a handler that subscribes or
   disposes a subscription during an invocation, its own included, affects the next invocation only
   (spec: "Handlers run from a snapshot taken at the call").
3. If a handler fails, the remaining handlers of that invocation are not called and the error
   reaches the caller unchanged (spec: "If a handler raises, the remaining handlers are not
   called").
4. Invoking with no subscription does nothing.
5. The same handler may be subscribed several times and is then called once per subscription, in
   order. Every subscription returns its own token, and disposing a token removes that subscription
   only (the spec removes the first equal handler; tokens remove the ambiguity).
6. Disposing a token twice, or after its subscription is gone, does nothing. A disposed token keeps
   no reference to the handler.
7. A scoped subscription is undone when the scope exits, also when the scope's body fails:

```csharp
using (planner.PlanBuilt.Subscribe(recorder.OnPlanBuilt))
{
    agent.Tick();
}
```

8. "Has subscribers" is true exactly when at least one subscription is active. Publishers build a
   payload only when someone listens: `if (Event.HasSubscribers) Event.Invoke(BuildPayload());`.
9. A handler may invoke the same event again; the nested invocation uses the subscriptions current
   at its own start.
10. Storage is copy-on-write: subscriptions live in an immutable array replaced on every subscribe
    and dispose, and an invocation iterates the array it read at its start. Invoking allocates no
    managed memory; subscribing and disposing allocate a new array (subscriptions change rarely,
    invocations are frequent).
11. Subscribing and disposing take a private lock and may happen on any thread; invoking reads the
    current array without a lock. Handlers run on the invoking thread; the core invokes events from
    the thread that ticks the agent.
12. Events are instance members of their publisher, never static; two events never share
    subscribers.
13. There is no clear operation: a discarded publisher becomes unreachable with its event, and
    subscribers that outlive a publisher dispose their tokens.

### Events of the core

| Publisher | Event | Payload | Defined by |
|---|---|---|---|
| Planner | plan built | cost of one planning call | #18 (planning.md) |
| Planner | plan decided | records of the returned plan | #18 (planning.md) |
| Planner | trace recorded | one step of the search | #18 (planning.md) |
| Agent | ticked | result of one tick of a running agent | #22 (execution.md) |
| Agent | plan changed | discarded plan, new plan, trigger, violation | #22 (execution.md) |
| Agent | stopped | stop reason | #22 (execution.md) |
| Agent | blackboard changed | snapshot of the blackboard | #22 (execution.md) |
| Shared fact channel | fact raised (`SharedFactChannel.FactRaised`) | key and value | #23 (execution.md) |
| Planning queue | frame processed (`PlanningQueue.FrameProcessed`) | plans built, agents deferred, time spent | #23 (execution.md) |

## Errors

- Subscribing a missing handler is a programming error.
- Errors raised by handlers propagate from the invocation unchanged (rule 3).

## Divergences

None. Tokens replace `add_handler`, `remove_handler` and `subscribed`, with the same order,
snapshot and error behavior.

## Engine notes

### Unity

- `HtnGraph.Events.HtnEvent<T>` with `HasSubscribers`, `Subscribe(Action<T>)` returning an
  `IDisposable` token, and `Invoke(T)`. A null handler throws `ArgumentNullException`.
- The array is read with `Volatile.Read`; the token is a private nested class.

### Native

The native core (`native/core/include/htn/events.hpp`, header-only, namespace `htn`,
[native](native.md)) implements rules 1, 2 and 4 to 13 (#63); rule 3 has no counterpart, since
the core uses no exceptions.

- **Types.** `htn::Event<Payload>` with `has_subscribers()`, `[[nodiscard]] subscribe(Handler)`
  (`Handler` is `std::function<void(const Payload&)>`) and `invoke(const Payload&) const`;
  `htn::EventSubscription` (the token: move-only, `is_active()`, `reset()`, the destructor resets);
  `htn::EventSubscriptionSet` (`add(EventSubscription&&)`, `reset()` newest first, `size()`, the
  destructor resets). An event is neither copyable nor movable.
- **Storage.** The event owns a `std::shared_ptr` to its state: a `std::mutex`, a
  `std::shared_ptr<const std::vector<Entry>>` snapshot (null when there is no subscription) and an
  id counter. An entry is the subscription's id and a `std::shared_ptr` to its handler, so copying a
  snapshot never copies a handler (a stateful callable keeps one state). Subscribing and removing
  lock, build a new vector with one entry more or less, publish it, and release the previous
  snapshot after unlocking (a handler destroyed there may subscribe or remove). Ids start at 1 and
  are never reused.
- **Invoke.** Locks only to copy the snapshot pointer, unlocks, then calls the snapshot's handlers in
  order on the calling thread; it allocates nothing (`Invoke_ThreeSubscribers_DoesNotAllocate`
  counts `operator new`). `has_subscribers()` reads an atomic count without locking.
- **Handles.** A handle holds a `std::weak_ptr` to the state, type-erased as
  `htn::detail::EventSource` so handles are not templates, and its entry id. `reset()` locks the
  state if it is still alive and removes the entry; if the event is gone, or being destroyed on
  another thread, it does nothing, so destruction order between events and handles does not matter.
  A handle never holds the handler (rule 6). Destroying a handle unsubscribes, unlike a C# token
  dropped without `Dispose`: a subscriber that must live as long as the publisher keeps the handle,
  and discarding the result of `subscribe` is a compiler warning (`-Wunused-result`).
- **Errors.** None returned. An empty handler is a precondition failure: `assert` in debug builds;
  otherwise `subscribe` adds nothing and returns an empty handle. Adapters check first (Unreal:
  `checkf`).
- **Tests.** `native/tests/event_tests.cpp` has every case of `HtnEventTests` with its C# name
  except the null handler and the two throwing handlers, the Unreal-specific cases (below) and
  `Invoke_ResubscribedHandler_RunsLast`, `Reset_RemovedSubscription_ReleasesHandler` and
  `HandleOutlivesEvent_ResetDoesNotCrash`. `ResetDuringEventDestruction_ConcurrentThreads_DoesNotCrash`
  resets a handle on one thread while its event is destroyed on another, 10,000 times;
  `HTN_SANITIZE_THREAD=ON` builds the tests with ThreadSanitizer ([native](native.md) rule 4).
- **Planner events (#65).** The native planner publishes the three planner events of the table above
  through `htn::Event`: `plan_built()`, `plan_decided()` and `trace_recorded()` ([planning](planning.md),
  "Native planner"). It reads `has_subscribers()` of each at the start of a plan call and builds a
  payload only for those that had subscribers then; payloads are views valid during the invocation.
  Because the core has no exceptions, a handler that must stop the call (a C# handler that throws)
  calls `Planner::abort_plan(code)`: the plan call fails with `Status::Callback` after that
  invocation and raises nothing more.
- **C ABI (ABI 6).** `htn_planner_subscribe(planner, event_kind, fn, user, &id)` adds a C handler
  (`htn_event_fn(kind, payload, user, context)`, the payload an `htn_planning_stats`,
  `htn_plan_decision` or `htn_trace_entry` view built in buffers the planner handle reuses) and
  `htn_planner_unsubscribe(planner, id)` removes it; a negative return aborts the plan call
  ([native](native.md) rules 21b and 22).
- **Unity bridge.** `NativeCorePlanner` subscribes a native planner event only while its C#
  `HtnEvent<T>` has subscribers, checked at the start of each plan call (the moment both planners
  read subscriber presence), through one static `[MonoPInvokeCallback]` entry point; the C# event is
  raised from the converted payload, and a handler's exception aborts the native call and is rethrown
  unchanged. `PlanDecided` is raised by the adapter from the returned result (no native subscription
  needed). `PlannerParityTests` compares the event sequences with the C# planner's.
- **Agent, queue and channel events (#68).** `htn::Agent` publishes `ticked()` (`htn::AgentTickResult`),
  `plan_changed()` (`htn::PlanChange`), `stopped()` (`htn::AgentStopReason`) and `blackboard_changed()`
  (the snapshot, a state the agent reuses), `htn::PlanningQueue` publishes `frame_processed()` and
  `htn::SharedFactChannel` `fact_raised()`, with the C# agent's order and presence rule (a payload is
  built only when the event has subscribers at the moment it would be raised). A handler that must stop
  the call calls `Agent::abort_tick(code)`, `PlanningQueue::abort_frame(code)` or
  `SharedFactChannel::abort_raise(code)`: the call fails with `Status::Callback` after that invocation
  (later fact subscribers are skipped), at the step where the C# exception would leave it. C ABI 8:
  `htn_agent_subscribe`, `htn_queue_subscribe` and `htn_channel_subscribe` with the kinds
  `HTN_AGENT_EVENT_*`, `HTN_QUEUE_EVENT_FRAME_PROCESSED` and `HTN_CHANNEL_EVENT_FACT_RAISED`, the payload
  views `htn_tick_result`, `htn_plan_change`, `htn_queue_frame` and `htn_shared_fact`; a negative return
  stops the call ([native](native.md) rule 21d).

### Unreal

`THtnEvent<PayloadType>` (`Public/Events/HtnEvent.h`), `FHtnEventSubscription` and
`FHtnEventSubscriptionSet` in `HtnGraphCore` wrap the native types (#63).

1. **Storage.** The native event's (above). `THtnEvent` holds a non-template
   `UE::HtnGraph::Private::FErasedEvent` over `htn::Event<const void*>`, which receives a pointer to
   the payload, so no core header reaches the public headers. `FHtnEventSubscription` and
   `FHtnEventSubscriptionSet` hold the native handle and set through a `TPimplPtr`
   (`Private/Events/HtnEventState.h`), so they are bitwise relocatable in a `TArray`.
2. **Invoke.** The native invoke: it takes the lock only to copy the snapshot pointer and allocates
   nothing; handlers run on the calling thread, which for the core is the thread that ticks the agent
   (the game thread in #69).
3. **Handles.** The native handle's weak reference: resetting after the event was destroyed does
   nothing, so agents and debuggers may outlive or predecease planners. Moving a handle empties the
   source; move-assigning resets the target first.
4. **RAII difference.** Destroying the handle unsubscribes (a C# token dropped without `Dispose`
   stays subscribed): a subscriber that lives as long as the publisher stores the handle, for
   example in an `FHtnEventSubscriptionSet` member. `Subscribe` is `[[nodiscard]]`; with UBT's
   flags a discarded handle is an error (`-Werror,-Wunused-result`, engine 5.9.0, checked manually).
5. **No exceptions.** A handler cannot abort an invocation; rule 3 has no counterpart.
6. **Payload type.** Handlers are `TFunction<void(const PayloadType&)>` and receive the payload by
   const reference; publishers pass immutable values or shared pointers to immutable data (for
   example `TSharedRef<const FHtnPlanningStats>`).
7. **Planner events (#65).** `FHtnPlanner::OnPlanBuilt()`, `OnPlanDecided()` and `OnTraceRecorded()`
   carry `FHtnPlanningStats`, `TArray<FHtnMethodDecomposition>` and `FHtnPlanningTraceEntry` by const
   reference. The planner subscribes the core's events only while the engine events have subscribers
   (read at the start of `Plan`) and converts the payload in that handler; `OnPlanDecided` is raised
   with the result's own `Decompositions` before the result is returned ([planning](planning.md),
   Unreal rules 8 to 16).
8. **Blueprint bridge.** Blueprint never sees `THtnEvent`; the `HtnGraph` module exposes
   `DECLARE_DYNAMIC_MULTICAST_DELEGATE_*` properties and broadcasts them from a core-event handler
   only while the dynamic delegate `IsBound()` (#69), whose order is not guaranteed.

An unbound `TFunction` passed to `Subscribe` fails `checkf` with `Subscribe requires a bound
handler`. The spec `HtnGraph.Core.Event` (`HtnGraphTests/Private/Core/Events/HtnEventSpec.cpp`) has
the C# cases with a reset handle for a disposed token (`Reset_Twice_DoesNothing`,
`Reset_OneOfTwoSubscriptionsOfSameHandler_OtherStillCalled`,
`Destructor_ScopedHandle_RemovesSubscription` for the renamed ones; no null-handler, throwing or
allocation case) and `Reset_AfterEventDestroyed_DoesNothing`,
`MoveAssign_ActiveHandle_ResetsPreviousSubscription`, `MoveConstruct_ActiveHandle_SourceIsEmpty`,
`SubscriptionSet_Reset_RemovesAll`, `SubscriptionSet_Destructor_RemovesAll`,
`ResetDuringEventDestruction_ConcurrentThreads_DoesNotCrash` and the three extra native cases.
