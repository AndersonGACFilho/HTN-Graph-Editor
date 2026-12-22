# Diagnostics

## Scope

Log lines for the planner and the agent (#25): the root tried, the methods considered and chosen,
the conditions that failed, each backtrack, each violation and replan with its reason, the plan
built and why the agent stopped. The Unity console sink and the log-level field come with #26.

## Concepts

- **Logger**: a sink (`IHtnLogger`) that says which levels it writes and receives whole lines. The
  core never writes to an engine console itself.
- **Attachment**: subscribing one logger to one agent's and its planner's events. Logging never
  queries the planner or the agent; it only reacts to their events.

## Behavior

1. Every line starts with `[<agentId>] `. Numbers use the invariant culture, durations two decimals,
   and a condition prints as `Condition.ToString()`, so log lines show conditions like the rest of
   the plugin.
2. A line is formatted only when its level is enabled; a disabled level costs one check.
3. The planner trace is subscribed only when Debug is enabled at attach time, so the planner builds
   no trace otherwise. A logger whose levels change must be attached again.
4. Lines:

| Source | Level | Message |
|---|---|---|
| Trace `RootStarted` | Debug | `Root <rootId>: planning` |
| Trace `CompoundExpanded` | Debug | `Task <taskId> at depth <depth>: feasible [<ids>], offered [<ids>]` |
| same entry, one line per infeasible method | Debug | `Task <taskId>: method <methodId> not feasible, failed [<conditions>]` |
| Trace `MethodFailed` | Debug | `Task <taskId>: method <methodId> failed, backtracking` |
| Trace `MethodApplied` | Debug | `Task <taskId>: method <methodId> applied over [<start>,<end>)` |
| Trace `PrimitivePlanned` | Debug | `Primitive <taskId> planned at position <index>` |
| Trace `PrimitiveRejected` | Debug | `Primitive <taskId>: preconditions do not hold [<conditions>]` |
| Trace `DepthLimitReached` | Warning | `Task <taskId>: depth limit <maxDepth> reached` |
| Trace `RootUnplanned` | Warning | `Root task <rootId> has no plan` |
| Plan change with a violation | Info | `Replanning: <Kind> at plan position <index>, target <targetId or none>, method <methodId or none>, failed [<conditions>]` |
| Plan change, `NoPlan` | Info | `Replanning: no current plan` |
| Plan change, other triggers | Info | `Replanning: plan completed`, `action failed`, `requested`, `root tasks changed` or `authority gained` |
| Plan change, new plan has tasks | Info | `Plan built in <ms> ms with <n> tasks: <id1>, <id2>, ...` |
| Plan change, new plan empty | Warning | `Plan is empty` |
| Plan change, unplanned roots | Warning | `Roots left out: [<ids>]` |
| Tick, a task ran | Debug | `Task <taskId> returned <Status>` |
| Tick, status `Failure` | Info | `Task <taskId> failed; plan discarded` |
| Tick, a task aborted | Info | `Task <taskId> aborted` |
| Stop, goal reached | Info | `Stopped: goal reached` |
| Stop, no plan | Warning | `Stopped: no plan` |
| Stop, stalled | Warning | `Stopped: stalled after <stallLimit> failing ticks` |

5. The duration of `Plan built in` is the last one the planner reported, which it reports before the
   agent raises the plan change. It is listened to only when Info is enabled.
6. Within one tick lines follow the events: trace lines while planning, then the replanning, plan and
   roots-left-out lines of the plan change, then the abort, task and failure lines of the tick, then
   the stop line. The replanning line always precedes the plan line of the same change.
7. Worked example (conformance case 3 at Info, agent `robot_1`):
   - tick 1: `[robot_1] Replanning: no current plan`, then
     `[robot_1] Plan built in 0.04 ms with 2 tasks: take_detour, cross_detour`;
   - tick 2: `[robot_1] Replanning: UnjustifiedMethod at plan position 0, target reach_exit, method
     reach_exit.safe_route, failed [route_is_dangerous = true]`, then
     `[robot_1] Plan built in 0.02 ms with 1 tasks: walk_direct`, then
     `[robot_1] Task take_detour aborted`.
   Durations vary. The plural `tasks` is kept for one task, as in the spec.
8. Disposing an attachment unsubscribes everything it subscribed; disposing it twice does nothing.
   Several loggers may be attached to one agent.
9. A logger that throws propagates the exception to whoever raised the event.

## Errors

- Null arguments to `Attach`, `HtnLogFormat.Conditions` and `HtnLogFormat.Ids` are programming
  errors.

## Divergences

- [D-C19-1](divergences.md): logging comes from event subscribers through `IHtnLogger`.
- [D-C19-2](divergences.md): extra lines beyond the spec's.

## Engine notes

### Unity

- `HtnGraph.Diagnostics`: `HtnLogLevel`, `IHtnLogger`, `NullHtnLogger.Instance`,
  `AgentLogging.Attach(agent, logger)` and `HtnLogFormat` (`Conditions`, `Ids`). The Unity console
  logger and the inspector's log level come with #26.
