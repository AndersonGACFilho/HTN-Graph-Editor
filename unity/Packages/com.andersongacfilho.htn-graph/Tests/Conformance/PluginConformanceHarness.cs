namespace HtnGraph.Tests.Conformance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Native;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>Runs a scenario against the plugin's planner and agent.</summary>
    public sealed class PluginConformanceHarness : IConformanceHarness
    {
        /// <summary>Every feature of ConformanceFeatures.All.</summary>
        public IReadOnlyCollection<string> Features => ConformanceFeatures.All;

        /// <summary>Plugin-only observations of the last Run (not part of fixtures).</summary>
        public HarnessObservations LastObservations { get; private set; }

        /// <summary>Whether the agent validates only after a change (true) or on every tick.</summary>
        internal bool ValidateOnlyWhenChanged { get; set; } = true;

        /// <summary>
        /// Makes the agent's validation function from the scenario's domain, or null for the C# core's
        /// <see cref="PlanValidator"/> (the validation parity tests observe every validation through it).
        /// </summary>
        internal Func<HtnGraph.Domain.Domain, Func<ExecutablePlan, IReadOnlyWorldState, PlanValidation>> ValidatorFactory { get; set; }

        /// <summary>
        /// Whether the episode runs on the native core's agent (<see cref="NativeCoreAgent"/> over a
        /// <see cref="NativeCorePlanner"/>, the cost summed from the planner's C# events) instead of the C# core's
        /// (#68); full replanning only, and the validator factory is not used.
        /// </summary>
        internal bool NativeAgent { get; set; }

        /// <summary>Builds the domain, strategy, planner, actions and agent, replays the scenario and returns the result.</summary>
        /// <param name="scenario">The scenario.</param>
        /// <returns>The observed result, in the fixture's shape.</returns>
        public ScenarioResult Run(Scenario scenario)
        {
            using var episode = new Episode(scenario, ValidateOnlyWhenChanged, ValidatorFactory, NativeAgent, observations => LastObservations = observations);
            return episode.Run();
        }

        private static string StatusText(TaskStatus? status)
        {
            switch (status)
            {
                case TaskStatus.Running:
                    return "running";
                case TaskStatus.Success:
                    return "success";
                case TaskStatus.Failure:
                    return "failure";
                default:
                    return null;
            }
        }

        private static TaskStatus ParseStatus(string text)
        {
            switch (text)
            {
                case "running":
                    return TaskStatus.Running;
                case "failure":
                    return TaskStatus.Failure;
                default:
                    return TaskStatus.Success;
            }
        }

        private static ExpectedViolation ToViolation(PlanViolation violation)
        {
            return violation == null
                ? null
                : new ExpectedViolation
                {
                    Kind = violation.Kind == PlanViolationKind.InfeasibleTask ? "INFEASIBLE_TASK" : "UNJUSTIFIED_METHOD",
                    PlanIndex = violation.PlanIndex,
                    ReplanTarget = violation.ReplanTarget?.Id,
                    Method = violation.Method?.Id,
                    FailedConditions = violation.FailedConditionKeys.ToList(),
                };
        }

        private static ExpectedReplan ToReplan(int tick, ReplanRecord record)
        {
            return new ExpectedReplan
            {
                Tick = tick,
                Trigger = record.Trigger.ToString(),
                Scope = record.Scope.ToString(),
                TargetCompound = record.TargetCompoundId,
                LevelsClimbed = record.LevelsClimbed,
                ExcludedMethods = record.ExcludedMethodIds.ToList(),
                SpliceStart = record.SpliceStart,
                Discarded = record.DiscardedTasks.Select(task => task.Id).ToList(),
                Inserted = record.InsertedCount,
            };
        }

        private static ExpectedDecomposition ToDecomposition(MethodDecomposition record)
        {
            return new ExpectedDecomposition
            {
                Method = record.Method.Id,
                Compound = record.CompoundTask.Id,
                Start = record.StartIndex,
                End = record.EndIndex,
                Depth = record.Depth,
                Candidates = record.Candidates.Select(method => method.Id).ToList(),
                Failed = record.Failed.Select(method => method.Id).ToList(),
            };
        }

        /// <summary>One replay of a scenario: the spec's episode loop around one agent.</summary>
        private sealed class Episode : IDisposable
        {
            private readonly Scenario _scenario;
            private readonly Action<HarnessObservations> _report;
            private readonly List<KeyValuePair<int, string>> _aborts = new List<KeyValuePair<int, string>>();
            private readonly ScenarioResult _result = new ScenarioResult
            {
                Plans = new List<List<ExpectedDecomposition>>(),
                PlanStats = new List<ExpectedPlanStats>(),
                TickLog = new List<ExpectedTick>(),
                Replans = new List<ExpectedReplan>(),
                Aborts = new List<ExpectedAbort>(),
            };

            private readonly PlanningCostRecorder _recorder = new PlanningCostRecorder();
            private readonly WorldState _blackboard = new WorldState();
            private readonly Constraint[] _goal;
            private readonly Constraint[] _terminal;
            private readonly Func<AgentTickResult> _tickAgent;
            private readonly Func<AgentStopReason?> _stopReason;
            private readonly HtnAgent _agent;
            private readonly NativeCoreAgent _nativeAgent;
            private readonly NativeCorePlanner _nativePlanner;
            private int _tick;
            private bool _done;
            private bool _succeeded;
            private List<MethodDecomposition> _segmentRecords;
            private List<double> _segmentRewards;

            public Episode(
                Scenario scenario,
                bool validateOnlyWhenChanged,
                Func<HtnGraph.Domain.Domain, Func<ExecutablePlan, IReadOnlyWorldState, PlanValidation>> validatorFactory,
                bool nativeAgent,
                Action<HarnessObservations> report)
            {
                _scenario = scenario;
                _report = report;
                _goal = ScenarioDomainFactory.Group("goal", scenario.Goal);
                _terminal = ScenarioDomainFactory.Group("terminal", scenario.Terminal);
                var (domain, roots) = ScenarioDomainFactory.Build(scenario);
                var options = scenario.MaxDepth.HasValue ? new PlannerOptions(scenario.MaxDepth.Value) : null;
                Planner planner = null;
                HtnGraph.Events.HtnEvent<PlanningStats> planBuilt;
                HtnGraph.Events.HtnEvent<IReadOnlyList<MethodDecomposition>> planDecided;
                if (nativeAgent)
                {
                    _nativePlanner = new NativeCorePlanner(domain, Strategy(scenario), options);
                    planBuilt = _nativePlanner.PlanBuilt;
                    planDecided = _nativePlanner.PlanDecided;
                    planBuilt.Subscribe(_recorder.OnPlanBuilt);
                    planDecided.Subscribe(_recorder.OnPlanDecided);
                }
                else
                {
                    planner = new Planner(domain, Strategy(scenario), options);
                    planBuilt = planner.PlanBuilt;
                    planDecided = planner.PlanDecided;
                    _recorder.Attach(planner);
                }

                planBuilt.Subscribe(stats => _result.PlanStats.Add(new ExpectedPlanStats
                {
                    Feasible = stats.FeasibleMethodIds.ToList(),
                    Tried = stats.TriedMethodIds.ToList(),
                    Backtracks = stats.Backtracks,
                    MaxDepth = stats.MaxDepth,
                }));
                planDecided.Subscribe(records => _result.Plans.Add(records.Select(ToDecomposition).ToList()));
                foreach (var fact in scenario.InitialState)
                {
                    _blackboard.Set(fact.Key, ScenarioDomainFactory.ToWorldValue(fact.Value));
                }

                ApplyChanges(0);
                HtnGraph.Events.HtnEvent<PlanChange> planChanged;
                HtnGraph.Events.HtnEvent<AgentTickResult> ticked;
                if (nativeAgent)
                {
                    if (scenario.ReplanMode == "partial")
                    {
                        throw new NotSupportedException("The native agent has no partial replanning yet (#74).");
                    }

                    _nativeAgent = new NativeCoreAgent(
                        _nativePlanner,
                        Actions(scenario),
                        new AgentContext(scenario.Id, _blackboard, new Random(0)),
                        roots,
                        new NativeAgentOptions(stallLimit: scenario.StallLimit, validateOnlyWhenChanged: validateOnlyWhenChanged));
                    _tickAgent = _nativeAgent.Tick;
                    _stopReason = () => _nativeAgent.StopReason;
                    planChanged = _nativeAgent.PlanChanged;
                    ticked = _nativeAgent.Ticked;
                }
                else
                {
                    _agent = new HtnAgent(
                        planner,
                        Actions(scenario),
                        new AgentContext(scenario.Id, _blackboard, new Random(0)),
                        roots,
                        new HtnAgentOptions(
                            stallLimit: scenario.StallLimit,
                            validateOnlyWhenChanged: validateOnlyWhenChanged,
                            replanMode: scenario.ReplanMode == "partial" ? ReplanMode.Partial : ReplanMode.Full),
                        validatorFactory == null ? new PlanValidator().Validate : validatorFactory(domain));
                    _tickAgent = _agent.Tick;
                    _stopReason = () => _agent.StopReason;
                    planChanged = _agent.PlanChanged;
                    ticked = _agent.Ticked;
                }

                if (scenario.Rewards != null && scenario.Rewards.Count > 0)
                {
                    _result.Returns = new List<ExpectedPlanReturns>();
                    planChanged.Subscribe(OnPlanChanged);
                    ticked.Subscribe(OnTicked);
                }
            }

            public void Dispose()
            {
                _nativeAgent?.Dispose();
                _nativePlanner?.Dispose();
            }

            public ScenarioResult Run()
            {
                var noPlan = false;
                var stalled = false;
                Evaluate();
                while (!_done && _tick < _scenario.MaxTicks)
                {
                    _tick++;
                    var tick = _tickAgent();
                    if (tick.Replan != null)
                    {
                        _result.Replans.Add(ToReplan(_tick, tick.Replan));
                    }

                    if (tick.Replanned && tick.PlannedTasks.Count == 0)
                    {
                        noPlan = true;
                        break;
                    }

                    ApplyChanges(_tick);
                    Evaluate();
                    _result.TickLog.Add(new ExpectedTick
                    {
                        Tick = _tick,
                        Task = tick.Task?.Id,
                        Status = StatusText(tick.Status),
                        Replanned = tick.Replanned,
                        Planned = tick.PlannedTasks.Select(task => task.Id).ToList(),
                        Remaining = tick.RemainingPlan.Select(task => task.Id).ToList(),
                        Violation = ToViolation(tick.Violation),
                    });
                    if (tick.StopReason == AgentStopReason.Stalled)
                    {
                        stalled = true;
                        break;
                    }
                }

                CloseSegment("end");
                _result.Aborts.AddRange(_aborts.Select(abort => new ExpectedAbort { Tick = abort.Key, Task = abort.Value }));
                _result.End = _succeeded ? "goal" : _done ? "failure" : noPlan ? "no_plan" : stalled ? "stall" : "budget";
                _result.Ticks = _tick;
                _result.Succeeded = _succeeded;
                var cost = _recorder.Snapshot();
                _result.Cost = new ExpectedPlanningCost
                {
                    PlansBuilt = cost.PlansBuilt,
                    Replans = cost.Replans,
                    Feasible = cost.FeasibleMethods,
                    Tried = cost.TriedMethods,
                    Backtracks = cost.Backtracks,
                    MaxDepth = cost.MaxDepth,
                    Decisions = cost.Decisions,
                };
                _report(new HarnessObservations(_aborts, _stopReason()));
                return _result;
            }

            private static IMethodSelectionStrategy Strategy(Scenario scenario)
            {
                var kind = scenario.Strategy?.Kind ?? "depthFirst";
                switch (kind)
                {
                    case "depthFirst":
                        return new DepthFirstStrategy();
                    case "declaredHeuristic":
                        return new DeclaredHeuristicStrategy(scenario.Strategy.Scores.ToDictionary(
                            score => score.MethodId,
                            score => score.Constant.HasValue ? MethodScores.Constant(score.Constant.Value) : MethodScores.FromKey(score.StateKey),
                            StringComparer.Ordinal));
                    default:
                        throw new InvalidOperationException(
                            "Scenario '" + scenario.Id + "' uses strategy kind '" + kind + "', which the harness does not support.");
                }
            }

            private ActionRegistry Actions(Scenario scenario)
            {
                var registry = new ActionRegistry();
                foreach (var primitive in scenario.Domain.Primitives)
                {
                    var id = primitive.Id;
                    var script = new Queue<TaskStatus>(
                        scenario.ActionScripts != null && scenario.ActionScripts.TryGetValue(id, out var statuses)
                            ? statuses.Select(ParseStatus)
                            : Enumerable.Empty<TaskStatus>());
                    registry.Register(
                        ScenarioDomainFactory.ActionIdPrefix + id,
                        () => new ScriptedAction(id, script, aborted => _aborts.Add(new KeyValuePair<int, string>(_tick, aborted))));
                }

                return registry;
            }

            private void ApplyChanges(int update)
            {
                foreach (var change in _scenario.Changes.Where(c => c.Update == update))
                {
                    foreach (var fact in change.Facts)
                    {
                        _blackboard.Set(fact.Key, ScenarioDomainFactory.ToWorldValue(fact.Value));
                    }
                }
            }

            private void Evaluate()
            {
                if (_goal != null && ConstraintEvaluation.AreSatisfied(_goal, _blackboard))
                {
                    _done = true;
                    _succeeded = true;
                }
                else if (_terminal != null && ConstraintEvaluation.AreSatisfied(_terminal, _blackboard))
                {
                    _done = true;
                }
            }

            private void OnPlanChanged(PlanChange change)
            {
                CloseSegment(change.Violation != null ? "violation" : "replan");
                if (change.NewPlan.Tasks.Count > 0)
                {
                    _segmentRecords = change.NewPlan.Decompositions.ToList();
                    _segmentRewards = new List<double>();
                }
            }

            private void OnTicked(AgentTickResult tick)
            {
                if (tick.Status == TaskStatus.Success && _segmentRewards != null)
                {
                    _segmentRewards.Add(_scenario.Rewards.TryGetValue(tick.Task.Id, out var reward) ? reward : 0.0);
                }
                else if (tick.Status == TaskStatus.Failure)
                {
                    CloseSegment("failure");
                }
            }

            private void CloseSegment(string reason)
            {
                if (_segmentRecords == null || _result.Returns == null)
                {
                    return;
                }

                _result.Returns.Add(new ExpectedPlanReturns
                {
                    Reason = reason,
                    Returns = SpanReturnCalculator.Compute(_segmentRewards, _segmentRecords).ToList(),
                });
                _segmentRecords = null;
                _segmentRewards = null;
            }
        }
    }
}
