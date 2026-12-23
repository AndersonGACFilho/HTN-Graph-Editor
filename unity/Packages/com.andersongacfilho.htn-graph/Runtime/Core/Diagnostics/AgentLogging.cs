namespace HtnGraph.Diagnostics
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using HtnGraph.Events;
    using HtnGraph.Execution;
    using HtnGraph.Planning;

    /// <summary>Turns the events of one agent and its planner into log lines; holds no state.</summary>
    public static class AgentLogging
    {
        /// <summary>
        /// Subscribes to the agent's and its planner's events; disposing the result unsubscribes all.
        /// The planner trace is subscribed only when Debug is enabled at attach time.
        /// </summary>
        /// <param name="agent">The agent.</param>
        /// <param name="logger">The sink.</param>
        /// <returns>A handle that unsubscribes everything when disposed.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static IDisposable Attach(HtnAgent agent, IHtnLogger logger)
        {
            if (agent == null)
            {
                throw new ArgumentNullException(nameof(agent));
            }

            if (logger == null)
            {
                throw new ArgumentNullException(nameof(logger));
            }

            return Attach(
                agent.Id,
                agent.Planner.Options.MaxDepth,
                agent.Options.StallLimit,
                logger,
                new AgentEvents(agent.Planner.TraceRecorded, agent.Planner.PlanBuilt, agent.PlanChanged, agent.Ticked, agent.Stopped));
        }

        /// <summary>
        /// Subscribes the writer of an agent with the given ID, depth limit and stall limit to the given events
        /// (those of an <see cref="HtnAgent"/> and its planner, or of an agent of another core with the same payloads).
        /// </summary>
        internal static IDisposable Attach(string agentId, int maxDepth, int stallLimit, IHtnLogger logger, AgentEvents events)
        {
            var writer = new Writer(agentId, maxDepth, stallLimit, logger);
            var subscriptions = new List<IDisposable>();
            if (logger.IsEnabled(HtnLogLevel.Debug))
            {
                subscriptions.Add(events.TraceRecorded.Subscribe(writer.OnTrace));
            }

            if (logger.IsEnabled(HtnLogLevel.Info))
            {
                subscriptions.Add(events.PlanBuilt.Subscribe(writer.OnPlanBuilt));
            }

            subscriptions.Add(events.PlanChanged.Subscribe(writer.OnPlanChanged));
            subscriptions.Add(events.Ticked.Subscribe(writer.OnTicked));
            subscriptions.Add(events.Stopped.Subscribe(writer.OnStopped));
            return new Handle(subscriptions);
        }

        private static string TriggerInWords(ReplanTrigger trigger)
        {
            switch (trigger)
            {
                case ReplanTrigger.PlanCompleted:
                    return "plan completed";
                case ReplanTrigger.ActionFailed:
                    return "action failed";
                case ReplanTrigger.Requested:
                    return "requested";
                case ReplanTrigger.RootTasksChanged:
                    return "root tasks changed";
                case ReplanTrigger.AuthorityGained:
                    return "authority gained";
                default:
                    return trigger.ToString();
            }
        }

        /// <summary>The events one writer listens to.</summary>
        internal readonly struct AgentEvents
        {
            /// <summary>Groups the events.</summary>
            public AgentEvents(
                HtnEvent<PlanningTraceEntry> traceRecorded,
                HtnEvent<PlanningStats> planBuilt,
                HtnEvent<PlanChange> planChanged,
                HtnEvent<AgentTickResult> ticked,
                HtnEvent<AgentStopReason> stopped)
            {
                TraceRecorded = traceRecorded;
                PlanBuilt = planBuilt;
                PlanChanged = planChanged;
                Ticked = ticked;
                Stopped = stopped;
            }

            /// <summary>The planner's trace.</summary>
            public HtnEvent<PlanningTraceEntry> TraceRecorded { get; }

            /// <summary>The planner's plan-built event.</summary>
            public HtnEvent<PlanningStats> PlanBuilt { get; }

            /// <summary>The agent's plan changes.</summary>
            public HtnEvent<PlanChange> PlanChanged { get; }

            /// <summary>The agent's tick results.</summary>
            public HtnEvent<AgentTickResult> Ticked { get; }

            /// <summary>The agent's stops.</summary>
            public HtnEvent<AgentStopReason> Stopped { get; }
        }

        private sealed class Writer
        {
            private readonly IHtnLogger _logger;
            private readonly string _prefix;
            private readonly int _maxDepth;
            private readonly int _stallLimit;
            private TimeSpan _lastDuration;

            public Writer(string agentId, int maxDepth, int stallLimit, IHtnLogger logger)
            {
                _logger = logger;
                _prefix = "[" + agentId + "] ";
                _maxDepth = maxDepth;
                _stallLimit = stallLimit;
            }

            public void OnPlanBuilt(PlanningStats stats)
            {
                _lastDuration = stats.Duration;
            }

            public void OnTrace(PlanningTraceEntry entry)
            {
                switch (entry.Kind)
                {
                    case PlanningTraceKind.RootStarted:
                        Write(HtnLogLevel.Debug, "Root ", entry.Task.Id, ": planning");
                        break;
                    case PlanningTraceKind.CompoundExpanded:
                        if (_logger.IsEnabled(HtnLogLevel.Debug))
                        {
                            _logger.Log(HtnLogLevel.Debug, _prefix + "Task " + entry.Task.Id + " at depth " + Invariant(entry.Depth)
                                + ": feasible " + HtnLogFormat.Ids(entry.FeasibleMethods.Select(m => m.Id))
                                + ", offered " + HtnLogFormat.Ids(entry.OfferedMethods.Select(m => m.Id)));
                            foreach (var infeasible in entry.InfeasibleMethods)
                            {
                                _logger.Log(HtnLogLevel.Debug, _prefix + "Task " + entry.Task.Id + ": method " + infeasible.Method.Id
                                    + " not feasible, failed " + HtnLogFormat.Conditions(infeasible.FailedConditions));
                            }
                        }

                        break;
                    case PlanningTraceKind.MethodFailed:
                        if (_logger.IsEnabled(HtnLogLevel.Debug))
                        {
                            _logger.Log(HtnLogLevel.Debug, _prefix + "Task " + entry.Task.Id + ": method " + entry.Method.Id + " failed, backtracking");
                        }

                        break;
                    case PlanningTraceKind.MethodApplied:
                        if (_logger.IsEnabled(HtnLogLevel.Debug))
                        {
                            _logger.Log(HtnLogLevel.Debug, _prefix + "Task " + entry.Task.Id + ": method " + entry.Method.Id
                                + " applied over [" + Invariant(entry.StartIndex) + "," + Invariant(entry.EndIndex) + ")");
                        }

                        break;
                    case PlanningTraceKind.PrimitivePlanned:
                        if (_logger.IsEnabled(HtnLogLevel.Debug))
                        {
                            _logger.Log(HtnLogLevel.Debug, _prefix + "Primitive " + entry.Task.Id + " planned at position " + Invariant(entry.StartIndex));
                        }

                        break;
                    case PlanningTraceKind.PrimitiveRejected:
                        if (_logger.IsEnabled(HtnLogLevel.Debug))
                        {
                            _logger.Log(HtnLogLevel.Debug, _prefix + "Primitive " + entry.Task.Id + ": preconditions do not hold "
                                + HtnLogFormat.Conditions(entry.FailedConditions));
                        }

                        break;
                    case PlanningTraceKind.DepthLimitReached:
                        if (_logger.IsEnabled(HtnLogLevel.Warning))
                        {
                            _logger.Log(HtnLogLevel.Warning, _prefix + "Task " + entry.Task.Id + ": depth limit "
                                + Invariant(_maxDepth) + " reached");
                        }

                        break;
                    case PlanningTraceKind.RootUnplanned:
                        Write(HtnLogLevel.Warning, "Root task ", entry.Task.Id, " has no plan");
                        break;
                }
            }

            public void OnPlanChanged(PlanChange change)
            {
                if (_logger.IsEnabled(HtnLogLevel.Info))
                {
                    _logger.Log(HtnLogLevel.Info, _prefix + ReplanningLine(change));
                    var replan = change.Replan;
                    if (replan != null && replan.Scope == ReplanScope.Partial)
                    {
                        _logger.Log(HtnLogLevel.Info, _prefix + "Partial replan: " + replan.Trigger + " -> " + replan.TargetCompoundId
                            + " (level " + Invariant(replan.LevelsClimbed) + "), excluded "
                            + (replan.ExcludedMethodIds.Count > 0 ? replan.ExcludedMethodIds[replan.ExcludedMethodIds.Count - 1] : "none")
                            + ", spliced " + Invariant(replan.DiscardedTasks.Count) + " -> " + Invariant(replan.InsertedCount)
                            + " at " + Invariant(replan.SpliceStart));
                    }

                    if (change.NewPlan.Tasks.Count > 0)
                    {
                        _logger.Log(HtnLogLevel.Info, _prefix + "Plan built in "
                            + _lastDuration.TotalMilliseconds.ToString("0.00", CultureInfo.InvariantCulture) + " ms with "
                            + Invariant(change.NewPlan.Tasks.Count) + " tasks: " + string.Join(", ", change.NewPlan.Tasks.Select(t => t.Id)));
                    }
                }

                if (change.NewPlan.Tasks.Count == 0)
                {
                    Write(HtnLogLevel.Warning, "Plan is empty");
                }

                if (change.UnplannedRoots.Count > 0 && _logger.IsEnabled(HtnLogLevel.Warning))
                {
                    _logger.Log(HtnLogLevel.Warning, _prefix + "Roots left out: " + HtnLogFormat.Ids(change.UnplannedRoots.Select(r => r.Id)));
                }
            }

            public void OnTicked(AgentTickResult result)
            {
                if (result.AbortedTask != null)
                {
                    Write(HtnLogLevel.Info, "Task ", result.AbortedTask.Id, " aborted");
                }

                if (result.Task == null || !result.Status.HasValue)
                {
                    return;
                }

                if (_logger.IsEnabled(HtnLogLevel.Debug))
                {
                    _logger.Log(HtnLogLevel.Debug, _prefix + "Task " + result.Task.Id + " returned " + result.Status.Value);
                }

                if (result.Status.Value == TaskStatus.Failure)
                {
                    Write(HtnLogLevel.Info, "Task ", result.Task.Id, " failed; plan discarded");
                }
            }

            public void OnStopped(AgentStopReason reason)
            {
                switch (reason)
                {
                    case AgentStopReason.GoalReached:
                        Write(HtnLogLevel.Info, "Stopped: goal reached");
                        break;
                    case AgentStopReason.NoPlan:
                        Write(HtnLogLevel.Warning, "Stopped: no plan");
                        break;
                    default:
                        if (_logger.IsEnabled(HtnLogLevel.Warning))
                        {
                            _logger.Log(HtnLogLevel.Warning, _prefix + "Stopped: stalled after "
                                + Invariant(_stallLimit) + " failing ticks");
                        }

                        break;
                }
            }

            private static string Invariant(int value)
            {
                return value.ToString(CultureInfo.InvariantCulture);
            }

            private static string ReplanningLine(PlanChange change)
            {
                var violation = change.Violation;
                if (violation != null)
                {
                    return "Replanning: " + violation.Kind + " at plan position " + Invariant(violation.PlanIndex)
                        + ", target " + (violation.ReplanTarget?.Id ?? "none") + ", method " + (violation.Method?.Id ?? "none")
                        + ", failed " + HtnLogFormat.Conditions(violation.FailedConditions);
                }

                return change.Trigger == ReplanTrigger.NoPlan ? "Replanning: no current plan" : "Replanning: " + TriggerInWords(change.Trigger);
            }

            private void Write(HtnLogLevel level, string first, string second = null, string third = null, string fourth = null)
            {
                if (_logger.IsEnabled(level))
                {
                    _logger.Log(level, _prefix + first + second + third + fourth);
                }
            }
        }

        private sealed class Handle : IDisposable
        {
            private List<IDisposable> _subscriptions;

            public Handle(List<IDisposable> subscriptions)
            {
                _subscriptions = subscriptions;
            }

            public void Dispose()
            {
                var subscriptions = _subscriptions;
                _subscriptions = null;
                if (subscriptions == null)
                {
                    return;
                }

                foreach (var subscription in subscriptions)
                {
                    subscription.Dispose();
                }
            }
        }
    }
}
