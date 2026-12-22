# Events

## Scope

The single event primitive of the core: a multicast event with disposable, scoped subscriptions
that the debugger, the profiler, the log and shared facts are built on (#14). The planner's and the
agent's own events are defined by #18 and #22.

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
