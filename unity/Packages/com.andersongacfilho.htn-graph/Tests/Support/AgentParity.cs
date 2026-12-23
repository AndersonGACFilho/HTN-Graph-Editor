namespace HtnGraph.Tests.Support
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using HtnGraph.Conditions;
    using HtnGraph.Diagnostics;
    using HtnGraph.Domain;
    using HtnGraph.Events;
    using HtnGraph.Execution;
    using HtnGraph.Native;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>
    /// Runs agent scripts on the C# core's <see cref="HtnAgent"/> (with <see cref="ReplanMode.Full"/>, its
    /// <see cref="SharedFactChannel"/> and <see cref="PlanningQueue"/>) or on the native core's
    /// <see cref="NativeCoreAgent"/>, <see cref="NativeSharedFactChannel"/> and <see cref="NativePlanningQueue"/>, and
    /// writes everything observable, in order, as text (#68): every tick result, plan change, stop, blackboard
    /// snapshot, planner event, action lifecycle call (with the pooled instance it ran on), log line, queue frame,
    /// exception, and the agents' state. Two cores are equal for a script when their texts are equal. Durations
    /// are left out: they are the only values that differ between runs.
    /// </summary>
    public sealed class AgentParity : IDisposable
    {
        private static readonly Regex Milliseconds = new Regex(@"\d+\.\d{2} ms", RegexOptions.CultureInvariant);

        private readonly List<AgentUnderTest> _agents = new List<AgentUnderTest>();
        private readonly List<object> _channels = new List<object>();
        private readonly List<object> _queues = new List<object>();
        private readonly List<IDisposable> _listeners = new List<IDisposable>();
        private int _instances;

        /// <summary>Creates a run on the native core (<paramref name="native"/>) or on the C# core.</summary>
        /// <param name="native">Whether the native core runs the script.</param>
        public AgentParity(bool native)
        {
            IsNative = native;
        }

        /// <summary>Whether the native core runs the script.</summary>
        public bool IsNative { get; }

        /// <summary>Everything observed, in order.</summary>
        public List<string> Log { get; } = new List<string>();

        /// <summary>The log as one text.</summary>
        public string Text => string.Join("\n", Log);

        /// <summary>Runs <paramref name="script"/> on one core, describes every agent at the end, and returns the text.</summary>
        /// <param name="native">Whether the native core runs the script.</param>
        /// <param name="script">The script.</param>
        /// <returns>The text.</returns>
        public static string Run(bool native, Action<AgentParity> script)
        {
            using var parity = new AgentParity(native);
            parity.Step("script", () => script(parity));
            for (var i = 0; i < parity._agents.Count; i++)
            {
                parity.Describe(i);
            }

            return parity.Text;
        }

        /// <summary>One tick result with every field.</summary>
        /// <param name="result">The result.</param>
        /// <returns>The text.</returns>
        public static string Describe(AgentTickResult result)
        {
            return "#" + result.TickIndex + " task=" + Id(result.Task) + " status=" + (result.Status?.ToString() ?? "-")
                + " trigger=" + (result.ReplanTrigger?.ToString() ?? "-") + " planned=[" + Ids(result.PlannedTasks)
                + "] remaining=[" + Ids(result.RemainingPlan) + "] violation=" + Describe(result.Violation)
                + " aborted=" + Id(result.AbortedTask) + " stop=" + (result.StopReason?.ToString() ?? "-")
                + " message=" + (result.Message ?? "-") + " waiting=" + result.WaitingForPlanning
                + " skipped=" + result.SkippedWithoutAuthority + " replan=" + Describe(result.Replan)
                + (result.Replanned ? " policy=" + Describe(result.PolicyOutcome) : string.Empty);
        }

        /// <summary>One plan change with both plans, records, cursors and roots.</summary>
        /// <param name="change">The change.</param>
        /// <returns>The text.</returns>
        public static string Describe(PlanChange change)
        {
            return "#" + change.TickIndex + " trigger=" + change.Trigger + " previous={" + Describe(change.PreviousPlan)
                + "} new={" + Describe(change.NewPlan) + "} violation=" + Describe(change.Violation)
                + " unplanned=[" + string.Join(",", change.UnplannedRoots.Select(r => r.Id)) + "] replan=" + Describe(change.Replan);
        }

        /// <summary>A plan: every task, its records and its cursor.</summary>
        /// <param name="plan">The plan.</param>
        /// <returns>The text.</returns>
        public static string Describe(ExecutablePlan plan)
        {
            return "tasks=[" + Ids(plan.Tasks) + "] all=" + PlannerParity.Describe(plan.Decompositions) + " " + ValidationParity.Describe(plan);
        }

        /// <summary>A violation with its kind, position, target, method, task, conditions, keys and state; "-" for none.</summary>
        /// <param name="violation">The violation.</param>
        /// <returns>The text.</returns>
        public static string Describe(PlanViolation violation)
        {
            return violation == null ? "-" : "(" + ValidationParity.Describe(new PlanValidation(violation)) + ")";
        }

        /// <summary>An exception: its type, message and parameter name (only the type of an ObjectDisposedException).</summary>
        /// <param name="exception">The exception.</param>
        /// <returns>The text.</returns>
        public static string Describe(Exception exception)
        {
            if (exception is ObjectDisposedException)
            {
                return nameof(ObjectDisposedException);
            }

            return exception.GetType().Name + ": " + exception.Message
                + (exception is ArgumentException argument && argument.ParamName != null ? " [" + argument.ParamName + "]" : string.Empty);
        }

        /// <summary>Creates a shared fact channel and returns its index.</summary>
        /// <param name="subscribe">Whether to log its FactRaised events (with the listening agents' blackboards).</param>
        /// <returns>The index.</returns>
        public int Channel(bool subscribe = true)
        {
            var index = _channels.Count;
            _channels.Add(IsNative ? new NativeSharedFactChannel() : (object)new SharedFactChannel());

            if (subscribe)
            {
                ObserveFacts(index);
            }

            return index;
        }

        /// <summary>Subscribes a handler logging every fact of a channel with the agents' blackboards.</summary>
        /// <param name="channel">The channel.</param>
        public void ObserveFacts(int channel)
        {
            var raised = _channels[channel] is NativeSharedFactChannel native ? native.FactRaised : ((SharedFactChannel)_channels[channel]).FactRaised;
            raised.Subscribe(fact => Log.Add("fact " + channel + " " + fact + " boards=" + Boards()));
        }

        /// <summary>Creates a planning queue and returns its index.</summary>
        /// <param name="maxPlansPerFrame">Plans per frame.</param>
        /// <param name="maxMillisecondsPerFrame">Time budget.</param>
        /// <param name="clock">Clock, or null.</param>
        /// <param name="subscribe">Whether to log its frames (the elapsed time too when a clock is given).</param>
        /// <returns>The index.</returns>
        public int Queue(int maxPlansPerFrame = 4, double maxMillisecondsPerFrame = 0, Func<TimeSpan> clock = null, bool subscribe = true)
        {
            var index = _queues.Count;
            var created = Step("queue", () =>
            {
                HtnEvent<PlanningQueueFrame> frames;
                if (IsNative)
                {
                    var queue = new NativePlanningQueue(maxPlansPerFrame, maxMillisecondsPerFrame, clock);
                    _queues.Add(queue);
                    frames = queue.FrameProcessed;
                }
                else
                {
                    var queue = new PlanningQueue(maxPlansPerFrame, maxMillisecondsPerFrame, clock);
                    _queues.Add(queue);
                    frames = queue.FrameProcessed;
                }

                if (subscribe)
                {
                    frames.Subscribe(frame => Log.Add("frame " + index + " built=" + frame.PlansBuilt + " deferred=" + frame.Deferred
                        + (clock != null ? " elapsed=" + frame.Elapsed.Ticks : string.Empty)));
                }
            });
            return created ? index : -1;
        }

        /// <summary>Subscribes a handler that throws to a queue's frames.</summary>
        /// <param name="queue">The queue.</param>
        public void ThrowOnFrame(int queue)
        {
            FrameEvent(queue).Subscribe(_ => throw new InvalidOperationException("frame handler failed"));
        }

        /// <summary>Subscribes a handler that throws to a channel's facts.</summary>
        /// <param name="channel">The channel.</param>
        public void ThrowOnFact(int channel)
        {
            var raised = _channels[channel] is NativeSharedFactChannel native ? native.FactRaised : ((SharedFactChannel)_channels[channel]).FactRaised;
            raised.Subscribe(_ => throw new InvalidOperationException("fact handler failed"));
        }

        /// <summary>Raises a fact on a channel.</summary>
        /// <param name="channel">The channel.</param>
        /// <param name="key">The key.</param>
        /// <param name="value">The value.</param>
        public void Raise(int channel, string key, WorldValue value)
        {
            Log.Add("raise " + channel + " " + key + "=" + value);
            Step("raise", () =>
            {
                if (_channels[channel] is NativeSharedFactChannel native)
                {
                    native.Raise(key, value);
                }
                else
                {
                    ((SharedFactChannel)_channels[channel]).Raise(key, value);
                }
            });
            Log.Add("boards " + Boards());
        }

        /// <summary>Processes one frame of a queue and logs what it built and who waits.</summary>
        /// <param name="queue">The queue.</param>
        public void ProcessFrame(int queue)
        {
            Step("process", () =>
            {
                var built = _queues[queue] is NativePlanningQueue native ? native.ProcessFrame() : ((PlanningQueue)_queues[queue]).ProcessFrame();
                Log.Add("processed " + queue + " built=" + built);
            });
            Log.Add("queue " + queue + " pending=" + PendingCount(queue) + " queued=[" + string.Join(",", _agents.Select(a => a.IsQueued(_queues[queue]))) + "]");
        }

        /// <summary>Processes frames until the queue is empty (at most <paramref name="limit"/>).</summary>
        /// <param name="queue">The queue.</param>
        /// <param name="limit">Most frames processed.</param>
        public void Drain(int queue, int limit = 64)
        {
            for (var i = 0; i < limit && PendingCount(queue) > 0; i++)
            {
                ProcessFrame(queue);
            }
        }

        /// <summary>Creates an agent from a spec and returns its index, or -1 when its construction threw (logged).</summary>
        /// <param name="spec">The spec.</param>
        /// <returns>The index.</returns>
        public int Agent(AgentSpec spec)
        {
            var index = -1;
            Step("agent " + spec.Id, () =>
            {
                var agent = new AgentUnderTest(this, spec, _agents.Count);
                _agents.Add(agent);
                index = agent.Index;
            });
            return index;
        }

        /// <summary>The C# domain an agent plans in.</summary>
        /// <param name="agent">The agent.</param>
        /// <returns>The domain.</returns>
        public HtnGraph.Domain.Domain DomainOf(int agent)
        {
            return _agents[agent].Domain;
        }

        /// <summary>The blackboard of an agent.</summary>
        /// <param name="agent">The agent.</param>
        /// <returns>The blackboard.</returns>
        public WorldState BlackboardOf(int agent)
        {
            return _agents[agent].Blackboard;
        }

        /// <summary>Ticks an agent <paramref name="times"/> times, logging each result or exception.</summary>
        /// <param name="agent">The agent.</param>
        /// <param name="times">Number of ticks.</param>
        public void Tick(int agent, int times = 1)
        {
            for (var i = 0; i < times; i++)
            {
                var a = _agents[agent];
                Step("tick " + a.Spec.Id, () =>
                {
                    a.LastTicked = null;
                    var result = a.Tick();
                    Log.Add("result " + a.Spec.Id + " " + Describe(result) + " sameAsTicked=" + ReferenceEquals(result, a.LastTicked));
                });
            }
        }

        /// <summary>Writes a blackboard value of an agent.</summary>
        /// <param name="agent">The agent.</param>
        /// <param name="key">The key.</param>
        /// <param name="value">The value.</param>
        public void Set(int agent, string key, WorldValue value)
        {
            Log.Add("set " + _agents[agent].Spec.Id + " " + key + "=" + value);
            _agents[agent].Blackboard.Set(key, value);
        }

        /// <summary>Sets the answer of an agent's switchable authority.</summary>
        /// <param name="agent">The agent.</param>
        /// <param name="value">The answer.</param>
        public void Authority(int agent, bool value)
        {
            Log.Add("authority " + _agents[agent].Spec.Id + "=" + value);
            _agents[agent].Authority.Value = value;
        }

        /// <summary>Makes an agent's switchable authority throw (or stop throwing).</summary>
        /// <param name="agent">The agent.</param>
        /// <param name="value">Whether it throws.</param>
        public void AuthorityThrows(int agent, bool value)
        {
            _agents[agent].Authority.Throws = value;
        }

        /// <summary>Replaces the roots of an agent with compounds or primitives of its domain, by ID.</summary>
        /// <param name="agent">The agent.</param>
        /// <param name="ids">The root IDs.</param>
        public void SetRootTasks(int agent, params string[] ids)
        {
            var a = _agents[agent];
            Step("roots " + a.Spec.Id, () => a.SetRootTasks(ids.Select(id => a.Domain.TryGetCompound(id, out var c) ? (ITask)c : a.Domain.GetPrimitive(id)).ToArray()));
        }

        /// <summary>Replaces the roots of an agent with the given list.</summary>
        /// <param name="agent">The agent.</param>
        /// <param name="roots">The roots.</param>
        public void SetRootTasks(int agent, IReadOnlyList<ITask> roots)
        {
            var a = _agents[agent];
            Step("roots " + a.Spec.Id, () => a.SetRootTasks(roots));
        }

        /// <summary>Asks an agent to replan.</summary>
        /// <param name="agent">The agent.</param>
        public void RequestReplan(int agent)
        {
            var a = _agents[agent];
            Step("request " + a.Spec.Id, a.RequestReplan);
        }

        /// <summary>Resumes an agent.</summary>
        /// <param name="agent">The agent.</param>
        public void Resume(int agent)
        {
            var a = _agents[agent];
            Step("resume " + a.Spec.Id, a.Resume);
        }

        /// <summary>Disposes an agent.</summary>
        /// <param name="agent">The agent.</param>
        public void DisposeAgent(int agent)
        {
            var a = _agents[agent];
            Step("dispose " + a.Spec.Id, a.Dispose);
        }

        /// <summary>Makes an agent listen to a channel and returns the listener's index.</summary>
        /// <param name="agent">The agent.</param>
        /// <param name="channel">The channel.</param>
        /// <param name="keys">Keys accepted; null or none accepts every key.</param>
        /// <returns>The index, or -1 when it threw.</returns>
        public int ListenTo(int agent, int channel, params string[] keys)
        {
            var index = -1;
            var a = _agents[agent];
            Step("listen " + a.Spec.Id, () =>
            {
                _listeners.Add(a.ListenTo(channel < 0 ? null : _channels[channel], keys == null || keys.Length == 0 ? null : keys));
                index = _listeners.Count - 1;
            });
            return index;
        }

        /// <summary>Disposes a listener.</summary>
        /// <param name="listener">The listener.</param>
        public void StopListening(int listener)
        {
            _listeners[listener].Dispose();
        }

        /// <summary>Logs the state of an agent: counters, stop, waiting, authority, plan, execution and blackboard.</summary>
        /// <param name="agent">The agent.</param>
        public void Describe(int agent)
        {
            var a = _agents[agent];
            Log.Add("state " + a.Spec.Id + " " + PlannerParity.Outcome(a.Describe));
        }

        /// <summary>Disposes every agent, planner, channel and queue (exceptions are logged).</summary>
        public void Dispose()
        {
            foreach (var agent in _agents)
            {
                Step("cleanup", agent.Release);
            }

            foreach (var channel in _channels.OfType<IDisposable>())
            {
                channel.Dispose();
            }

            foreach (var queue in _queues.OfType<IDisposable>())
            {
                queue.Dispose();
            }
        }

        private static string Id(ITask task)
        {
            return task?.Id ?? "-";
        }

        private static string Ids(IEnumerable<ITask> tasks)
        {
            return string.Join(",", tasks.Select(t => t.Id));
        }

        private static string Describe(ReplanRecord replan)
        {
            return replan == null
                ? "-"
                : "(" + replan.Trigger + " " + replan.Scope + " target=" + (replan.TargetCompoundId ?? "-") + " levels=" + replan.LevelsClimbed
                    + " excluded=[" + string.Join(",", replan.ExcludedMethodIds) + "] splice=" + replan.SpliceStart
                    + " discarded=[" + Ids(replan.DiscardedTasks) + "] inserted=" + replan.InsertedCount
                    + " violation=" + Describe(replan.Violation) + ")";
        }

        private static string Describe(ReplanPolicyOutcome? outcome)
        {
            return outcome.HasValue ? outcome.Value.Decision + "/" + outcome.Value.ConsecutiveTicks + "/" + outcome.Value.Reason : "-";
        }

        private HtnEvent<PlanningQueueFrame> FrameEvent(int queue)
        {
            return _queues[queue] is NativePlanningQueue native ? native.FrameProcessed : ((PlanningQueue)_queues[queue]).FrameProcessed;
        }

        private int PendingCount(int queue)
        {
            if (queue < 0 || queue >= _queues.Count)
            {
                return 0;
            }

            return _queues[queue] is NativePlanningQueue native ? native.PendingCount : ((PlanningQueue)_queues[queue]).PendingCount;
        }

        private string Boards()
        {
            return string.Join(" ", _agents.Select(a => a.Spec.Id + ":" + a.Blackboard + "v" + a.Blackboard.Version));
        }

        private bool Step(string name, Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception exception)
            {
                Log.Add("threw " + name + " " + Describe(exception));
                return false;
            }
        }

        /// <summary>An authority whose answer the script sets; it can also throw.</summary>
        private sealed class Switch : IAuthority
        {
            public bool Value { get; set; } = true;

            public bool Throws { get; set; }

            public bool HasAuthority => Throws ? throw new InvalidOperationException("authority failed") : Value;
        }

        /// <summary>A logger writing every line into the log, durations replaced.</summary>
        private sealed class LineLogger : IHtnLogger
        {
            private readonly List<string> _log;

            public LineLogger(List<string> log)
            {
                _log = log;
            }

            public bool IsEnabled(HtnLogLevel level)
            {
                return true;
            }

            public void Log(HtnLogLevel level, string message)
            {
                _log.Add("log " + level + " " + Milliseconds.Replace(message, "N ms"));
            }
        }

        /// <summary>An action driven by its spec's script; every call is logged with the instance it ran on.</summary>
        private sealed class ScriptedAction : HtnAction
        {
            private readonly AgentUnderTest _agent;
            private readonly string _actionId;
            private readonly int _instance;

            public ScriptedAction(AgentUnderTest agent, string actionId, int instance)
            {
                _agent = agent;
                _actionId = actionId;
                _instance = instance;
            }

            public override void OnStart(AgentContext context)
            {
                Call("OnStart", context);
            }

            public override TaskStatus Tick(AgentContext context)
            {
                Call("Tick", context);
                var status = _agent.Next(_actionId);
                if ((int)status == -1)
                {
                    throw new InvalidOperationException("scripted failure of " + _actionId);
                }

                return status;
            }

            public override void OnEnd(AgentContext context, TaskStatus status)
            {
                Call("OnEnd:" + status, context);
            }

            public override void OnAbort(AgentContext context)
            {
                Call("OnAbort", context);
            }

            private void Call(string phase, AgentContext context)
            {
                _agent.Owner.Log.Add("action " + context.AgentId + " " + phase + " " + _actionId + "#" + _instance + " tick=" + context.TickIndex
                    + " board=" + context.Blackboard);
                _agent.Spec.Hook?.Invoke(phase, _actionId, context);
            }
        }

        /// <summary>One agent of either core, with its planner, registry, events and log subscriptions.</summary>
        private sealed class AgentUnderTest
        {
            private readonly Dictionary<string, Queue<TaskStatus>> _scripts = new Dictionary<string, Queue<TaskStatus>>(StringComparer.Ordinal);
            private readonly HtnAgent _managed;
            private readonly NativeCoreAgent _native;
            private readonly NativeCorePlanner _nativePlanner;
            private bool _released;

            public AgentUnderTest(AgentParity owner, AgentSpec spec, int index)
            {
                Owner = owner;
                Spec = spec;
                Index = index;
                Domain = spec.Domain();
                Blackboard = new WorldState();
                foreach (var (key, value) in spec.State ?? Array.Empty<(string, WorldValue)>())
                {
                    Blackboard.Set(key, value);
                }

                foreach (var script in spec.Scripts ?? new Dictionary<string, TaskStatus[]>())
                {
                    _scripts[script.Key] = new Queue<TaskStatus>(script.Value);
                }

                var registry = new ActionRegistry();
                foreach (var actionId in spec.ActionIds?.Invoke(Domain) ?? Domain.Primitives.Select(p => p.ActionId).Where(id => id != null).Distinct())
                {
                    var id = actionId;
                    registry.Register(id, () => new ScriptedAction(this, id, ++owner._instances));
                }

                var context = new AgentContext(spec.Id, Blackboard, new Random(spec.Seed));
                var roots = spec.Roots(Domain);
                var strategy = spec.Strategy?.Invoke() ?? new DepthFirstStrategy();
                IAuthority authority = spec.SwitchableAuthority ? Authority : null;
                var queue = spec.Queue >= 0 ? owner._queues[spec.Queue] : null;
                if (owner.IsNative)
                {
                    _nativePlanner = new NativeCorePlanner(Domain, strategy, spec.PlannerOptions);
                    try
                    {
                        _native = new NativeCoreAgent(
                            _nativePlanner,
                            registry,
                            context,
                            roots,
                            new NativeAgentOptions(spec.Goal, spec.StallLimit, spec.ValidateOnlyWhenChanged, (NativePlanningQueue)queue, authority));
                    }
                    catch
                    {
                        _nativePlanner.Dispose();
                        throw;
                    }

                    Subscribe(_native.Ticked, _native.PlanChanged, _native.Stopped, _native.BlackboardChanged);
                    SubscribePlanner(_nativePlanner.PlanBuilt, _nativePlanner.PlanDecided, _nativePlanner.TraceRecorded);
                    if (spec.Logging)
                    {
                        NativeAgentLogging.Attach(_native, new LineLogger(owner.Log));
                    }
                }
                else
                {
                    var planner = new Planner(Domain, strategy, spec.PlannerOptions);
                    _managed = new HtnAgent(
                        planner,
                        registry,
                        context,
                        roots,
                        new HtnAgentOptions(spec.Goal, spec.StallLimit, spec.ValidateOnlyWhenChanged, (PlanningQueue)queue, authority, ReplanMode.Full));
                    Subscribe(_managed.Ticked, _managed.PlanChanged, _managed.Stopped, _managed.BlackboardChanged);
                    SubscribePlanner(planner.PlanBuilt, planner.PlanDecided, planner.TraceRecorded);
                    if (spec.Logging)
                    {
                        AgentLogging.Attach(_managed, new LineLogger(owner.Log));
                    }
                }
            }

            public AgentParity Owner { get; }

            public AgentSpec Spec { get; }

            public int Index { get; }

            public HtnGraph.Domain.Domain Domain { get; }

            public WorldState Blackboard { get; }

            public Switch Authority { get; } = new Switch();

            public AgentTickResult LastTicked { get; set; }

            public AgentTickResult Tick()
            {
                return _native != null ? _native.Tick() : _managed.Tick();
            }

            public void SetRootTasks(IReadOnlyList<ITask> roots)
            {
                if (_native != null)
                {
                    _native.SetRootTasks(roots);
                }
                else
                {
                    _managed.SetRootTasks(roots);
                }
            }

            public void RequestReplan()
            {
                if (_native != null)
                {
                    _native.RequestReplan();
                }
                else
                {
                    _managed.RequestReplan();
                }
            }

            public void Resume()
            {
                if (_native != null)
                {
                    _native.Resume();
                }
                else
                {
                    _managed.Resume();
                }
            }

            public void Dispose()
            {
                if (_native != null)
                {
                    _native.Dispose();
                }
                else
                {
                    _managed.Dispose();
                }
            }

            public IDisposable ListenTo(object channel, string[] keys)
            {
                return _native != null
                    ? _native.ListenTo((NativeSharedFactChannel)channel, keys)
                    : _managed.ListenTo((SharedFactChannel)channel, keys);
            }

            public bool IsQueued(object queue)
            {
                return queue is NativePlanningQueue native ? native.IsQueued(_native) : ((PlanningQueue)queue).IsQueued(_managed);
            }

            public TaskStatus Next(string actionId)
            {
                return _scripts.TryGetValue(actionId, out var queue) && queue.Count > 0 ? queue.Dequeue() : TaskStatus.Success;
            }

            public string Describe()
            {
                string execution;
                if (_native != null)
                {
                    var e = _native.CurrentExecution;
                    execution = e == null ? "-" : e.Task.Id + " " + e.State + " " + (e.LastStatus?.ToString() ?? "-") + " " + e.Action.GetType().Name;
                }
                else
                {
                    var e = _managed.CurrentExecution;
                    execution = e == null ? "-" : e.Task.Id + " " + e.State + " " + (e.LastStatus?.ToString() ?? "-") + " " + e.Action.GetType().Name;
                }

                var ticks = _native != null ? _native.TickCount : _managed.TickCount;
                var stop = _native != null ? _native.StopReason : _managed.StopReason;
                var waiting = _native != null ? _native.IsWaitingForPlanning : _managed.IsWaitingForPlanning;
                var authority = _native != null ? _native.HadAuthority : _managed.HadAuthority;
                var plan = _native != null ? _native.Plan : _managed.Plan;
                var roots = _native != null ? _native.RootTasks : _managed.RootTasks;
                return "ticks=" + ticks.ToString(CultureInfo.InvariantCulture) + " stop=" + (stop?.ToString() ?? "-") + " waiting=" + waiting
                    + " authority=" + authority + " roots=[" + Ids(roots) + "] plan={" + AgentParity.Describe(plan) + "} execution=" + execution
                    + " board=" + Blackboard + " version=" + Blackboard.Version;
            }

            public void Release()
            {
                if (_released)
                {
                    return;
                }

                _released = true;
                Dispose();
                _nativePlanner?.Dispose();
            }

            private void Subscribe(
                HtnEvent<AgentTickResult> ticked, HtnEvent<PlanChange> changed, HtnEvent<AgentStopReason> stopped, HtnEvent<IReadOnlyWorldState> snapshot)
            {
                if (Spec.ThrowOnTicked)
                {
                    ticked.Subscribe(_ => throw new InvalidOperationException("ticked handler failed"));
                }

                if (!Spec.Subscribe)
                {
                    return;
                }

                ticked.Subscribe(result =>
                {
                    LastTicked = result;
                    Owner.Log.Add("ticked " + Spec.Id + " " + AgentParity.Describe(result));
                });
                changed.Subscribe(change => Owner.Log.Add("changed " + Spec.Id + " " + AgentParity.Describe(change)));
                stopped.Subscribe(reason => Owner.Log.Add("stopped " + Spec.Id + " " + reason));
                snapshot.Subscribe(state => Owner.Log.Add("snapshot " + Spec.Id + " " + state));
                if (Spec.WriteOnTicked != null)
                {
                    ticked.Subscribe(result => Blackboard.Set(Spec.WriteOnTicked, WorldValue.FromInt(result.TickIndex)));
                }
            }

            private void SubscribePlanner(
                HtnEvent<PlanningStats> built, HtnEvent<IReadOnlyList<MethodDecomposition>> decided, HtnEvent<PlanningTraceEntry> trace)
            {
                if (Spec.ThrowOnPlanDecided)
                {
                    decided.Subscribe(_ => throw new InvalidOperationException("decided handler failed"));
                }

                if (!Spec.SubscribePlanner)
                {
                    return;
                }

                built.Subscribe(stats => Owner.Log.Add("planner " + Spec.Id + " " + PlannerParity.Describe(stats)));
                decided.Subscribe(records => Owner.Log.Add("planner " + Spec.Id + " decided " + PlannerParity.Describe(records)));
                trace.Subscribe(entry => Owner.Log.Add("planner " + Spec.Id + " " + PlannerParity.Describe(entry)));
            }
        }
    }
}
