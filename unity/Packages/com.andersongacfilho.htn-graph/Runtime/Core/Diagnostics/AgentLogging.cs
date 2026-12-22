namespace HtnGraph.Diagnostics
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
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

            var writer = new Writer(agent, logger);
            var subscriptions = new List<IDisposable>();
            if (logger.IsEnabled(HtnLogLevel.Debug))
            {
                subscriptions.Add(agent.Planner.TraceRecorded.Subscribe(writer.OnTrace));
            }

            if (logger.IsEnabled(HtnLogLevel.Info))
            {
                subscriptions.Add(agent.Planner.PlanBuilt.Subscribe(writer.OnPlanBuilt));
            }

            subscriptions.Add(agent.PlanChanged.Subscribe(writer.OnPlanChanged));
            subscriptions.Add(agent.Ticked.Subscribe(writer.OnTicked));
            subscriptions.Add(agent.Stopped.Subscribe(writer.OnStopped));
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

        private sealed class Writer
        {
            private readonly HtnAgent _agent;
            private readonly IHtnLogger _logger;
            private readonly string _prefix;
            private TimeSpan _lastDuration;

            public Writer(HtnAgent agent, IHtnLogger logger)
            {
                _agent = agent;
                _logger = logger;
                _prefix = "[" + agent.Id + "] ";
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
                                + Invariant(_agent.Planner.Options.MaxDepth) + " reached");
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
                                + Invariant(_agent.Options.StallLimit) + " failing ticks");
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
