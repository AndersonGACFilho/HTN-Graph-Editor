namespace HtnGraph.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Events;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>Owns, validates, replans and executes the plan of one NPC.</summary>
    public sealed class HtnAgent : IDisposable
    {
        private readonly ActionRegistry _actions;
        private readonly ActionInstancePool _pool;
        private readonly HtnAgentOptions _options;
        private readonly Func<ExecutablePlan, IReadOnlyWorldState, PlanValidation> _validate;
        private readonly List<IDisposable> _listeners = new List<IDisposable>();
        private ITask[] _rootTasks;
        private ReplanTrigger? _pendingRequest;
        private ExecutablePlan _failedPlan;
        private long? _lastVersion;
        private bool _actionEnded;
        private int _consecutiveFailures;
        private bool _disposed;
        private ExecutablePlan _cutPlan;
        private ReplanTrigger _queuedTrigger;
        private PlanViolation _queuedViolation;
        private PlanningResult _storedResult;
        private long _storedVersion;
        private readonly PartialReplanner _partialReplanner;
        private int _failedPosition;
        private ReplanRecord _tickReplan;
        private IReadOnlyList<string> _failedExclusions;
        private readonly IReplanPolicy _policy;
        private PlanViolation _standingViolation;
        private string _violationIdentity;
        private int _consecutiveViolationTicks;
        private ReplanPolicyOutcome? _tickPolicyOutcome;

        /// <summary>Creates an agent; the planner becomes owned by this agent.</summary>
        /// <param name="planner">The planner, owned by this agent from now on.</param>
        /// <param name="actions">Registry resolving the primitives' action IDs.</param>
        /// <param name="context">Context handed to actions.</param>
        /// <param name="rootTasks">Root tasks planned on every replan, in order; copied.</param>
        /// <param name="options">Settings, or null for the defaults.</param>
        /// <exception cref="ArgumentNullException">An argument other than options is null, or a root is null.</exception>
        /// <exception cref="InvalidOperationException">A reachable primitive has no registered action, or the planner is owned.</exception>
        public HtnAgent(
            Planner planner, ActionRegistry actions, AgentContext context, IReadOnlyList<ITask> rootTasks, HtnAgentOptions options = null)
            : this(planner, actions, context, rootTasks, options, new PlanValidator().Validate)
        {
        }

        internal HtnAgent(
            Planner planner,
            ActionRegistry actions,
            AgentContext context,
            IReadOnlyList<ITask> rootTasks,
            HtnAgentOptions options,
            Func<ExecutablePlan, IReadOnlyWorldState, PlanValidation> validate)
        {
            Planner = planner ?? throw new ArgumentNullException(nameof(planner));
            _actions = actions ?? throw new ArgumentNullException(nameof(actions));
            Context = context ?? throw new ArgumentNullException(nameof(context));
            _validate = validate ?? throw new ArgumentNullException(nameof(validate));
            _options = options ?? new HtnAgentOptions();
            _rootTasks = CheckedRoots(rootTasks);
            if (planner.IsOwned)
            {
                throw new InvalidOperationException("Planner is already owned by agent '" + planner.OwnerAgentId + "'.");
            }

            planner.IsOwned = true;
            planner.OwnerAgentId = Id;
            _pool = new ActionInstancePool(actions);
            _partialReplanner = new PartialReplanner(planner, new PlanValidator());
            _policy = _options.ReplanPolicy ?? new ImmediateReplanPolicy();
        }

        /// <summary>Identifier taken from the context.</summary>
        public string Id => Context.AgentId;

        /// <summary>Planner used for every replan.</summary>
        public Planner Planner { get; }

        /// <summary>Context handed to actions.</summary>
        public AgentContext Context { get; }

        /// <summary>The agent's blackboard (Context.Blackboard).</summary>
        public WorldState Blackboard => Context.Blackboard;

        /// <summary>Root tasks planned on every replan, in order.</summary>
        public IReadOnlyList<ITask> RootTasks => _rootTasks;

        /// <summary>Plan being executed; ExecutablePlan.Empty when there is none.</summary>
        public ExecutablePlan Plan { get; private set; } = ExecutablePlan.Empty;

        /// <summary>Execution of the current primitive, or null when none has started.</summary>
        public ActionExecution CurrentExecution { get; private set; }

        /// <summary>Number of ticks run.</summary>
        public long TickCount { get; private set; }

        /// <summary>Whether the agent is stopped.</summary>
        public bool IsStopped => StopReason.HasValue;

        /// <summary>Why the agent stopped, or null.</summary>
        public AgentStopReason? StopReason { get; private set; }

        /// <summary>Whether the agent is waiting in its planning queue or holds a plan not yet adopted.</summary>
        public bool IsWaitingForPlanning => _storedResult != null || (Queue != null && Queue.IsQueued(this));

        /// <summary>Whether the last tick had authority; true before the first tick.</summary>
        public bool HadAuthority { get; private set; } = true;

        internal bool IsDisposed => _disposed;

        internal IAuthority Authority => _options.Authority;

        internal HtnAgentOptions Options => _options;

        private PlanningQueue Queue => _options.PlanningQueue;

        /// <summary>Raised once per tick of a running agent with its result.</summary>
        public HtnEvent<AgentTickResult> Ticked { get; } = new HtnEvent<AgentTickResult>();

        /// <summary>Raised whenever the agent replaces its plan.</summary>
        public HtnEvent<PlanChange> PlanChanged { get; } = new HtnEvent<PlanChange>();

        /// <summary>Raised once when the agent stops, after Ticked of the same tick.</summary>
        public HtnEvent<AgentStopReason> Stopped { get; } = new HtnEvent<AgentStopReason>();

        /// <summary>Raised at the start of a tick when the blackboard changed since the previous tick, with a snapshot.</summary>
        public HtnEvent<IReadOnlyWorldState> BlackboardChanged { get; } = new HtnEvent<IReadOnlyWorldState>();

        /// <summary>Runs one tick: observe, check the goal, replan when needed, execute one step, report.</summary>
        /// <returns>What happened in this tick.</returns>
        /// <exception cref="ObjectDisposedException">The agent was disposed.</exception>
        public AgentTickResult Tick()
        {
            EnsureNotDisposed();
            if (IsStopped)
            {
                return new AgentTickResult(TickCount, null, null, null, null, Plan.RemainingTasks, null, null, StopReason, MessageFor(StopReason.Value));
            }

            TickCount++;
            Context.TickIndex = TickCount;
            _tickReplan = null;
            _failedExclusions = null;
            _tickPolicyOutcome = null;
            if (!Authority.HasAuthority)
            {
                HadAuthority = false;
                return Finish(SkipWithoutAuthority());
            }

            if (!HadAuthority)
            {
                HadAuthority = true;
                _pendingRequest = ReplanTrigger.AuthorityGained;
            }

            var changed = Observe();
            var actionEnded = _actionEnded;
            _actionEnded = false;

            if (_options.Goal != null && _options.Goal.IsSatisfied(Blackboard))
            {
                var aborted = AbortCurrent();
                Queue?.Remove(this);
                _storedResult = null;
                _cutPlan = null;
                Plan = ExecutablePlan.Empty;
                _failedPlan = null;
                _pendingRequest = null;
                return Finish(Stop(AgentStopReason.GoalReached, null, null, null, null, aborted));
            }

            ReplanTrigger? trigger;
            PlanViolation violation;
            PrimitiveTask abortedTask = null;
            if (_storedResult != null)
            {
                if (!TryAdoptStoredResult(out trigger, out violation))
                {
                    return Finish(Waiting(null));
                }
            }
            else if (Queue != null && Queue.IsQueued(this))
            {
                if (_pendingRequest.HasValue)
                {
                    _queuedTrigger = _pendingRequest.Value;
                    _queuedViolation = null;
                    _pendingRequest = null;
                }

                return Finish(Waiting(null));
            }
            else
            {
                trigger = DecideTrigger(changed || actionEnded || !_options.ValidateOnlyWhenChanged, out violation);
                var repaired = false;
                if (trigger == ReplanTrigger.UnjustifiedMethod)
                {
                    var context = ConsultPolicy(violation, out var partialCandidate, out var fullCandidate);
                    if (_tickPolicyOutcome.Value.Decision == ReplanDecision.Continue)
                    {
                        trigger = null;
                    }
                    else if (context.CandidateBuilt)
                    {
                        abortedTask = partialCandidate != null
                            ? InstallPartial(trigger.Value, violation, partialCandidate)
                            : InstallFull(trigger.Value, violation, context.GetCandidate()?.Plan ?? ExecutablePlan.Empty, fullCandidate.UnplannedRoots);
                        repaired = true;
                    }
                }
                else
                {
                    _violationIdentity = null;
                    _consecutiveViolationTicks = 0;
                }

                if (!repaired && trigger.HasValue && _options.ReplanMode == ReplanMode.Partial)
                {
                    repaired = TryPartialReplan(trigger.Value, violation, out abortedTask);
                }

                if (trigger.HasValue && !repaired && Queue != null)
                {
                    return Finish(Waiting(Enqueue(trigger.Value, violation)));
                }

                if (trigger.HasValue && !repaired)
                {
                    abortedTask = Replan(trigger.Value, violation);
                }
            }

            IReadOnlyList<PrimitiveTask> plannedTasks = null;
            if (trigger.HasValue)
            {
                plannedTasks = Plan.Tasks;
                if (Plan.IsComplete)
                {
                    return Finish(Stop(AgentStopReason.NoPlan, trigger, plannedTasks, violation, null, abortedTask));
                }
            }

            var task = Plan.Current;
            var status = Execute(task);
            if (status == TaskStatus.Failure)
            {
                _consecutiveFailures++;
            }
            else
            {
                _consecutiveFailures = 0;
            }

            if (_consecutiveFailures >= _options.StallLimit)
            {
                return Finish(Stop(AgentStopReason.Stalled, trigger, plannedTasks, violation, task, abortedTask, status));
            }

            return Finish(new AgentTickResult(TickCount, task, status, trigger, plannedTasks, Plan.RemainingTasks, violation, abortedTask, null, null));
        }

        /// <summary>Writes facts from <paramref name="channel"/> into the blackboard; disposing the result stops listening.</summary>
        /// <param name="channel">The channel.</param>
        /// <param name="keys">Keys to accept; null accepts every key.</param>
        /// <returns>A handle that stops listening when disposed; the agent disposes it in Dispose.</returns>
        /// <exception cref="ArgumentNullException">channel is null.</exception>
        /// <exception cref="ObjectDisposedException">The agent was disposed.</exception>
        public IDisposable ListenTo(SharedFactChannel channel, IReadOnlyCollection<string> keys = null)
        {
            EnsureNotDisposed();
            if (channel == null)
            {
                throw new ArgumentNullException(nameof(channel));
            }

            var accepted = keys == null ? null : new HashSet<string>(keys, StringComparer.Ordinal);
            var handle = channel.FactRaised.Subscribe(fact =>
            {
                if (accepted != null && !accepted.Contains(fact.Key))
                {
                    return;
                }

                if (Blackboard.TryGetValue(fact.Key, out var current) && current.Equals(fact.Value))
                {
                    return;
                }

                Blackboard.Set(fact.Key, fact.Value);
            });
            _listeners.Add(handle);
            return handle;
        }

        /// <summary>Replaces the root tasks; the next tick aborts the running action and replans.</summary>
        /// <param name="rootTasks">The new roots, in order; copied.</param>
        /// <exception cref="ArgumentNullException">rootTasks or an element is null.</exception>
        /// <exception cref="InvalidOperationException">A reachable primitive has no registered action.</exception>
        /// <exception cref="ObjectDisposedException">The agent was disposed.</exception>
        public void SetRootTasks(IReadOnlyList<ITask> rootTasks)
        {
            EnsureNotDisposed();
            _rootTasks = CheckedRoots(rootTasks);
            _pendingRequest = ReplanTrigger.RootTasksChanged;
            _storedResult = null;
            StopReason = null;
        }

        /// <summary>Asks for a replan from the roots on the next tick; clears a stop.</summary>
        /// <exception cref="ObjectDisposedException">The agent was disposed.</exception>
        public void RequestReplan()
        {
            EnsureNotDisposed();
            _pendingRequest = ReplanTrigger.Requested;
            _storedResult = null;
            StopReason = null;
        }

        /// <summary>Clears a stop; the next tick replans.</summary>
        /// <exception cref="ObjectDisposedException">The agent was disposed.</exception>
        public void Resume()
        {
            EnsureNotDisposed();
            StopReason = null;
            _pendingRequest = ReplanTrigger.Requested;
            _storedResult = null;
        }

        /// <summary>Aborts the running action and releases the agent's subscriptions.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            AbortCurrent();
            Plan = ExecutablePlan.Empty;
            Queue?.Remove(this);
            _storedResult = null;
            foreach (var listener in _listeners)
            {
                listener.Dispose();
            }

            _listeners.Clear();
            _disposed = true;
        }

        internal void PlanFromQueue()
        {
            try
            {
                _storedResult = Planner.Plan(_rootTasks, Blackboard);
                _storedVersion = Blackboard.Version;
            }
            catch
            {
                _pendingRequest = _queuedTrigger;
                throw;
            }
        }

        private static string MessageFor(AgentStopReason reason, int failures = 0)
        {
            switch (reason)
            {
                case AgentStopReason.GoalReached:
                    return "Goal reached.";
                case AgentStopReason.NoPlan:
                    return "No valid plan.";
                default:
                    return "Stalled after " + failures + " failing ticks.";
            }
        }

        private bool Observe()
        {
            var version = Blackboard.Version;
            if (_lastVersion == version)
            {
                return false;
            }

            _lastVersion = version;
            if (BlackboardChanged.HasSubscribers)
            {
                BlackboardChanged.Invoke(Blackboard.Copy());
            }

            return true;
        }

        private ReplanTrigger? DecideTrigger(bool validationDue, out PlanViolation violation)
        {
            violation = null;
            if (_pendingRequest.HasValue)
            {
                return _pendingRequest;
            }

            if (Plan.IsComplete)
            {
                return Plan.Tasks.Count == 0 ? ReplanTrigger.NoPlan : ReplanTrigger.PlanCompleted;
            }

            if (validationDue)
            {
                _standingViolation = _validate(Plan, Blackboard).Violation;
            }

            violation = _standingViolation;
            return violation == null ? (ReplanTrigger?)null : TriggerFor(violation);
        }

        private static ReplanTrigger TriggerFor(PlanViolation violation)
        {
            return violation.Kind == PlanViolationKind.InfeasibleTask ? ReplanTrigger.InfeasibleTask : ReplanTrigger.UnjustifiedMethod;
        }

        private PrimitiveTask Enqueue(ReplanTrigger trigger, PlanViolation violation)
        {
            var aborted = AbortCurrent();
            _cutPlan = _cutPlan ?? _failedPlan ?? Plan;
            _failedPlan = null;
            Plan = ExecutablePlan.Empty;
            _pendingRequest = null;
            _queuedTrigger = trigger;
            _queuedViolation = violation;
            Queue.Enqueue(this);
            return aborted;
        }

        private bool TryAdoptStoredResult(out ReplanTrigger? trigger, out PlanViolation violation)
        {
            var result = _storedResult;
            _storedResult = null;
            var plan = result.HasPlan ? ExecutablePlan.FromResult(result) : ExecutablePlan.Empty;
            if (Blackboard.Version != _storedVersion)
            {
                var found = _validate(plan, Blackboard).Violation;
                if (found != null)
                {
                    _queuedTrigger = TriggerFor(found);
                    _queuedViolation = found;
                    Queue.Enqueue(this);
                    trigger = null;
                    violation = null;
                    return false;
                }
            }

            trigger = _queuedTrigger;
            violation = _queuedViolation;
            var previous = _cutPlan ?? ExecutablePlan.Empty;
            _cutPlan = null;
            Plan = plan;
            _tickReplan = FullRecord(trigger.Value, violation, previous, Plan);
            PlanInstalled();
            if (PlanChanged.HasSubscribers)
            {
                PlanChanged.Invoke(new PlanChange(TickCount, previous, Plan, trigger.Value, violation, result.UnplannedRoots, _tickReplan));
            }

            return true;
        }

        private AgentTickResult SkipWithoutAuthority()
        {
            var aborted = AbortCurrent();
            Plan = ExecutablePlan.Empty;
            Queue?.Remove(this);
            _storedResult = null;
            _cutPlan = null;
            _failedPlan = null;
            return new AgentTickResult(
                TickCount, null, null, null, null, Plan.RemainingTasks, null, aborted, null, null, skippedWithoutAuthority: true);
        }

        private AgentTickResult Waiting(PrimitiveTask abortedTask)
        {
            return new AgentTickResult(TickCount, null, null, null, null, Plan.RemainingTasks, null, abortedTask, null, null, true);
        }

        private PrimitiveTask Replan(ReplanTrigger trigger, PlanViolation violation)
        {
            var result = Planner.Plan(_rootTasks, Blackboard);
            return InstallFull(trigger, violation, result.HasPlan ? ExecutablePlan.FromResult(result) : ExecutablePlan.Empty, result.UnplannedRoots);
        }

        private PrimitiveTask InstallFull(ReplanTrigger trigger, PlanViolation violation, ExecutablePlan plan, IReadOnlyList<ITask> unplannedRoots)
        {
            var aborted = AbortCurrent();
            var previous = _failedPlan ?? Plan;
            Plan = plan;
            _pendingRequest = null;
            _failedPlan = null;
            _tickReplan = FullRecord(trigger, violation, previous, Plan);
            PlanInstalled();
            if (PlanChanged.HasSubscribers)
            {
                PlanChanged.Invoke(new PlanChange(TickCount, previous, Plan, trigger, violation, unplannedRoots, _tickReplan));
            }

            return aborted;
        }

        private PrimitiveTask InstallPartial(ReplanTrigger trigger, PlanViolation violation, PartialReplanOutcome outcome)
        {
            var aborted = outcome.ReplacesRunningAction ? AbortCurrent() : null;
            var previous = Plan;
            Plan = outcome.Plan;
            _pendingRequest = null;
            _tickReplan = outcome.Record;
            PlanInstalled();
            if (PlanChanged.HasSubscribers)
            {
                PlanChanged.Invoke(new PlanChange(TickCount, previous, Plan, trigger, violation, Array.Empty<ITask>(), _tickReplan));
            }

            return aborted;
        }

        private void PlanInstalled()
        {
            _standingViolation = null;
            _violationIdentity = null;
            _consecutiveViolationTicks = 0;
            _policy.Reset();
        }

        private ReplanPolicyContext ConsultPolicy(PlanViolation violation, out PartialReplanOutcome partialCandidate, out PlanningResult fullCandidate)
        {
            var identity = violation.Kind + "|" + violation.Method?.Id + "|" + violation.ReplanTarget?.Id + "|" + RecordStart(violation);
            _consecutiveViolationTicks = identity == _violationIdentity ? _consecutiveViolationTicks + 1 : 1;
            _violationIdentity = identity;
            PartialReplanOutcome partial = null;
            PlanningResult full = null;
            var context = new ReplanPolicyContext(violation, _consecutiveViolationTicks, Plan, Blackboard, () =>
            {
                if (_options.ReplanMode == ReplanMode.Partial)
                {
                    var outcome = _partialReplanner.TryReplan(
                        Plan, new PartialReplanRequest(ReplanTrigger.UnjustifiedMethod, Plan.ExecutedCount + violation.PlanIndex, violation), Blackboard);
                    if (outcome.Succeeded)
                    {
                        partial = outcome;
                        return new ReplanCandidate(outcome.Plan, ReplanScope.Partial);
                    }

                    _failedExclusions = outcome.Record.ExcludedMethodIds;
                }

                full = Planner.Plan(_rootTasks, Blackboard);
                return full.HasPlan ? new ReplanCandidate(ExecutablePlan.FromResult(full), ReplanScope.Full) : null;
            });
            var decision = _policy.ShouldReplan(context);
            _tickPolicyOutcome = new ReplanPolicyOutcome(decision, _consecutiveViolationTicks, context.Reason ?? decision.ToString());
            partialCandidate = partial;
            fullCandidate = full;
            return context;
        }

        private int RecordStart(PlanViolation violation)
        {
            var cursor = Plan.ExecutedCount;
            foreach (var record in Plan.Decompositions)
            {
                if (record.Method == violation.Method && record.CompoundTask == violation.ReplanTarget
                    && Math.Max(record.StartIndex - cursor, 0) == violation.PlanIndex)
                {
                    return record.StartIndex;
                }
            }

            return cursor + violation.PlanIndex;
        }

        private ReplanRecord FullRecord(ReplanTrigger trigger, PlanViolation violation, ExecutablePlan previous, ExecutablePlan current)
        {
            return new ReplanRecord(trigger, ReplanScope.Full, violation, null, 0, _failedExclusions, 0, previous.RemainingTasks, current.Tasks.Count);
        }

        private bool TryPartialReplan(ReplanTrigger trigger, PlanViolation violation, out PrimitiveTask abortedTask)
        {
            abortedTask = null;
            if ((trigger != ReplanTrigger.ActionFailed && trigger != ReplanTrigger.InfeasibleTask && trigger != ReplanTrigger.UnjustifiedMethod)
                || Plan.Tasks.Count == 0)
            {
                return false;
            }

            var position = trigger == ReplanTrigger.ActionFailed ? _failedPosition : Plan.ExecutedCount + violation.PlanIndex;
            var outcome = _partialReplanner.TryReplan(Plan, new PartialReplanRequest(trigger, position, violation), Blackboard);
            if (!outcome.Succeeded)
            {
                _failedExclusions = outcome.Record.ExcludedMethodIds;
                return false;
            }

            abortedTask = InstallPartial(trigger, violation, outcome);
            return true;
        }

        private TaskStatus Execute(PrimitiveTask task)
        {
            if (CurrentExecution == null)
            {
                CurrentExecution = new ActionExecution(task, _pool.Rent(task.ActionId));
            }

            var execution = CurrentExecution;
            var status = execution.Tick(Context);
            switch (status)
            {
                case TaskStatus.Running:
                    Plan = Plan.StartCurrent();
                    break;
                case TaskStatus.Success:
                    CurrentExecution = null;
                    _pool.Return(task.ActionId, execution.Action);
                    _actionEnded = true;
                    task.ApplyExecutionEffects(Blackboard);
                    Plan = Plan.Advance();
                    break;
                default:
                    CurrentExecution = null;
                    _pool.Return(task.ActionId, execution.Action);
                    _actionEnded = true;
                    _pendingRequest = ReplanTrigger.ActionFailed;
                    if (_options.ReplanMode == ReplanMode.Partial)
                    {
                        _failedPosition = Plan.ExecutedCount;
                    }
                    else
                    {
                        _failedPlan = Plan;
                        Plan = ExecutablePlan.Empty;
                    }

                    break;
            }

            return status;
        }

        private PrimitiveTask AbortCurrent()
        {
            var execution = CurrentExecution;
            if (execution == null)
            {
                return null;
            }

            CurrentExecution = null;
            if (!execution.Abort(Context))
            {
                return null;
            }

            _pool.Return(execution.Task.ActionId, execution.Action);
            return execution.Task;
        }

        private AgentTickResult Stop(
            AgentStopReason reason,
            ReplanTrigger? trigger,
            IReadOnlyList<PrimitiveTask> plannedTasks,
            PlanViolation violation,
            PrimitiveTask task,
            PrimitiveTask abortedTask,
            TaskStatus? status = null)
        {
            StopReason = reason;
            return new AgentTickResult(
                TickCount, task, status, trigger, plannedTasks, Plan.RemainingTasks, violation, abortedTask, reason,
                MessageFor(reason, _consecutiveFailures));
        }

        private AgentTickResult Finish(AgentTickResult result)
        {
            if (result.Replanned)
            {
                result.Replan = _tickReplan;
            }

            result.PolicyOutcome = _tickPolicyOutcome;

            if (Ticked.HasSubscribers)
            {
                Ticked.Invoke(result);
            }

            if (result.StopReason.HasValue && Stopped.HasSubscribers)
            {
                Stopped.Invoke(result.StopReason.Value);
            }

            return result;
        }

        private ITask[] CheckedRoots(IReadOnlyList<ITask> rootTasks)
        {
            if (rootTasks == null)
            {
                throw new ArgumentNullException(nameof(rootTasks));
            }

            var roots = rootTasks.ToArray();
            if (roots.Any(root => root == null))
            {
                throw new ArgumentNullException(nameof(rootTasks), "A root task is null");
            }

            var missing = new List<PrimitiveTask>();
            var seenPrimitives = new HashSet<PrimitiveTask>();
            var seenCompounds = new HashSet<CompoundTask>();
            var pending = new Stack<ITask>(roots.Reverse());
            while (pending.Count > 0)
            {
                switch (pending.Pop())
                {
                    case PrimitiveTask primitive when seenPrimitives.Add(primitive):
                        if (primitive.ActionId == null || !_actions.Contains(primitive.ActionId))
                        {
                            missing.Add(primitive);
                        }

                        break;
                    case CompoundTask compound when seenCompounds.Add(compound):
                        foreach (var subtask in compound.Methods.SelectMany(method => method.Subtasks).Reverse())
                        {
                            pending.Push(subtask);
                        }

                        break;
                }
            }

            if (missing.Count > 0)
            {
                throw new InvalidOperationException("Primitive tasks [" + string.Join(", ", missing.Select(p => p.Id))
                    + "] have no action or use action ids that are not registered: ["
                    + string.Join(", ", missing.Select(p => p.ActionId ?? "none")) + "].");
            }

            return roots;
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(HtnAgent));
            }
        }
    }
}
