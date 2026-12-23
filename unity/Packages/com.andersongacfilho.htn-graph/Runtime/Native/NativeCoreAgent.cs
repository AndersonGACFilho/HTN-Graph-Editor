namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Runtime.ExceptionServices;
    using System.Runtime.InteropServices;
    using System.Text;
    using HtnGraph.Domain;
    using HtnGraph.Events;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.World;

    /// <summary>
    /// The C# core's <see cref="HtnAgent"/> API (immediate full replanning) over one native agent (#68, ABI 8): the
    /// native core runs the tick loop, validation and planning (through a <see cref="NativeCorePlanner"/>, whose C#
    /// events fire as when the C# agent plans), while actions stay C#: the native core drives each phase and the
    /// agent runs it on instances of the <see cref="ActionRegistry"/> through an <see cref="ActionInstancePool"/>.
    /// The context's C# blackboard stays the truth for users and actions; the native agent works on a native copy
    /// kept in sync at every boundary between C# and native code. The goal and the authority are evaluated in C#.
    /// Results, plans, violations and event payloads are the C# core's types over the C# domain's tasks. A native
    /// event is subscribed only while its C# event has subscribers, checked at the start of each tick. Single owner,
    /// not thread-safe; dispose it to release the native agent.
    /// </summary>
    public sealed class NativeCoreAgent : IDisposable
    {
        private const int TickedEvent = 0;
        private const int PlanChangedEvent = 1;
        private const int StoppedEvent = 2;
        private const int BlackboardChangedEvent = 3;
        private const int EventKinds = 4;
        private const int MessageCapacity = 1024;
        private const int ViolationBuffers = 3;
        private const string ImmediatePolicyReason = "immediate";

        private readonly ActionRegistry _actions;
        private readonly ActionInstancePool _pool;
        private readonly NativeAgentOptions _options;
        private readonly NativeDomain _native;
        private readonly PlanCallSink _sink = new PlanCallSink();
        private readonly List<string> _actionIds = new List<string>();
        private readonly HashSet<string> _registered = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<NativeTaskRef> _nativeRoots = new List<NativeTaskRef>();
        private readonly long[] _subscriptions = new long[EventKinds];
        private readonly List<NativeFactListener> _listeners = new List<NativeFactListener>();
        private readonly IntPtr[] _violationHandles = new IntPtr[ViolationBuffers];
        private readonly PlanViolation[] _violations = new PlanViolation[ViolationBuffers];
        private readonly string[] _keyNames;
        private NativeWorldState _board;
        private GCHandle _sinkHandle;
        private IntPtr _agent;
        private IntPtr _actionsHandle;
        private IntPtr _planHandle;
        private ITask[] _rootTasks;
        private long _managedVersion;
        private long _nativeVersion;
        private HtnAction _instance;
        private NativeActionExecution _execution;
        private AgentTickResult _tickResult;
        private ReplanRecord _tickReplan;
        private ExecutablePlan _plan;
        private bool _hadStored;
        private bool _disposed;
        private HtnNativeAgentInfo _finalInfo;

        /// <summary>Creates an agent; the planner becomes owned by this agent.</summary>
        /// <param name="planner">The planner, owned by this agent from now on; it must outlive the agent.</param>
        /// <param name="actions">Registry resolving the primitives' action IDs.</param>
        /// <param name="context">Context handed to actions; its blackboard is the agent's.</param>
        /// <param name="rootTasks">Root tasks planned on every replan, in order; copied, and matched by ID with the native domain.</param>
        /// <param name="options">Settings, or null for the defaults.</param>
        /// <exception cref="ArgumentNullException">An argument other than options is null, or a root is null.</exception>
        /// <exception cref="ArgumentException">A primitive or compound root is not in the planner's native domain.</exception>
        /// <exception cref="InvalidOperationException">A reachable primitive has no registered action, or the planner is owned.</exception>
        /// <exception cref="ObjectDisposedException">The planner was disposed.</exception>
        public NativeCoreAgent(
            NativeCorePlanner planner, ActionRegistry actions, AgentContext context, IReadOnlyList<ITask> rootTasks, NativeAgentOptions options = null)
        {
            Planner = planner ?? throw new ArgumentNullException(nameof(planner));
            _actions = actions ?? throw new ArgumentNullException(nameof(actions));
            Context = context ?? throw new ArgumentNullException(nameof(context));
            _options = options ?? new NativeAgentOptions();
            var roots = CheckedRoots(rootTasks);
            _native = planner.NativeDomain;
            planner.ToNativeRoots(roots, _nativeRoots, nameof(rootTasks));
            _pool = new ActionInstancePool(actions);
            _keyNames = new string[_native.KeyCount];
            for (var key = 0; key < _keyNames.Length; key++)
            {
                _keyNames[key] = _native.KeyName(key);
            }

            try
            {
                Create(roots);
            }
            catch
            {
                Release();
                throw;
            }

            if (planner.IsOwned)
            {
                Release();
                throw new InvalidOperationException("Planner is already owned by agent '" + planner.OwnerAgentId + "'.");
            }

            planner.IsOwned = true;
            planner.OwnerAgentId = Id;
            planner.HasLiveAgent = true;
            _rootTasks = roots;
            _options.PlanningQueue?.Attach(this);
        }

        /// <summary>Identifier taken from the context.</summary>
        public string Id => Context.AgentId;

        /// <summary>Planner used for every replan.</summary>
        public NativeCorePlanner Planner { get; }

        /// <summary>Context handed to actions.</summary>
        public AgentContext Context { get; }

        /// <summary>The agent's blackboard (Context.Blackboard), the truth the native copy follows.</summary>
        public WorldState Blackboard => Context.Blackboard;

        /// <summary>Root tasks planned on every replan, in order.</summary>
        public IReadOnlyList<ITask> RootTasks => _rootTasks;

        /// <summary>The settings.</summary>
        public NativeAgentOptions Options => _options;

        /// <summary>Plan being executed, at the native cursor; ExecutablePlan.Empty when there is none.</summary>
        public ExecutablePlan Plan
        {
            get
            {
                if (_agent == IntPtr.Zero)
                {
                    return ExecutablePlan.Empty;
                }

                if (_plan == null)
                {
                    HtnNative.AgentPlan(_agent, _planHandle);
                    _plan = ReadPlan(_planHandle);
                }

                return _plan;
            }
        }

        /// <summary>Execution of the current primitive, or null when none has started.</summary>
        public NativeActionExecution CurrentExecution
        {
            get
            {
                var info = Info();
                if (info.ExecutionTask < 0 || _execution == null)
                {
                    return null;
                }

                _execution.State = (ActionExecutionState)info.ExecutionState;
                _execution.LastStatus = info.ExecutionLastStatus < 0 ? null : (TaskStatus?)info.ExecutionLastStatus;
                return _execution;
            }
        }

        /// <summary>Number of ticks run.</summary>
        public long TickCount => Info().TickCount;

        /// <summary>Whether the agent is stopped.</summary>
        public bool IsStopped => StopReason.HasValue;

        /// <summary>Why the agent stopped, or null.</summary>
        public AgentStopReason? StopReason
        {
            get
            {
                var reason = Info().StopReason;
                return reason < 0 ? null : (AgentStopReason?)reason;
            }
        }

        /// <summary>Whether the agent is waiting in its planning queue or holds a plan not yet adopted.</summary>
        public bool IsWaitingForPlanning => Info().WaitingForPlanning != 0;

        /// <summary>Whether the last tick had authority; true before the first tick.</summary>
        public bool HadAuthority => Info().HadAuthority != 0;

        /// <summary>Raised once per tick of a running agent with its result.</summary>
        public HtnEvent<AgentTickResult> Ticked { get; } = new HtnEvent<AgentTickResult>();

        /// <summary>Raised whenever the agent replaces its plan.</summary>
        public HtnEvent<PlanChange> PlanChanged { get; } = new HtnEvent<PlanChange>();

        /// <summary>Raised once when the agent stops, after Ticked of the same tick.</summary>
        public HtnEvent<AgentStopReason> Stopped { get; } = new HtnEvent<AgentStopReason>();

        /// <summary>Raised at the start of a tick when the blackboard changed since the previous tick, with a snapshot.</summary>
        public HtnEvent<IReadOnlyWorldState> BlackboardChanged { get; } = new HtnEvent<IReadOnlyWorldState>();

        /// <summary>Whether the native agent is alive (not disposed).</summary>
        internal bool IsAlive => _agent != IntPtr.Zero;

        /// <summary>The native agent handle.</summary>
        internal IntPtr Handle => _agent;

        /// <summary>The native domain the agent plans in.</summary>
        internal NativeDomain NativeDomain => _native;

        /// <summary>Runs one tick: observe, check the goal, replan when needed, execute one step, report.</summary>
        /// <returns>What happened in this tick.</returns>
        /// <exception cref="ObjectDisposedException">The agent was disposed.</exception>
        /// <remarks>Exceptions of actions, the goal, the authority, the planner and event handlers propagate as from the C# agent.</remarks>
        public AgentTickResult Tick()
        {
            EnsureNotDisposed();
            HtnNative.AgentGetInfo(_agent, out var info);
            if (info.StopReason < 0)
            {
                Context.TickIndex = info.TickCount + 1;
            }

            var queue = _options.PlanningQueue;
            _hadStored = info.WaitingForPlanning != 0 && (queue == null || !queue.IsQueued(this));
            SyncEvent(TickedEvent, Ticked.HasSubscribers);
            SyncEvent(StoppedEvent, Stopped.HasSubscribers);
            SyncEvent(BlackboardChangedEvent, BlackboardChanged.HasSubscribers);
            _tickResult = null;
            _tickReplan = null;
            Array.Clear(_violationHandles, 0, _violationHandles.Length);
            Array.Clear(_violations, 0, _violations.Length);
            int status;
            BeginCall();
            try
            {
                status = HtnNative.AgentTick(_agent);
            }
            finally
            {
                EndCall();
            }

            ThrowIfFailed(status);
            var result = _tickResult;
            _tickResult = null;
            if (result != null)
            {
                return result;
            }

            HtnNative.AgentResult(_agent, out var raw);
            return Result(raw);
        }

        /// <summary>Writes facts from <paramref name="channel"/> into the blackboard; disposing the result stops listening.</summary>
        /// <param name="channel">The channel.</param>
        /// <param name="keys">Keys to accept; null accepts every key.</param>
        /// <returns>A handle that stops listening when disposed; the agent disposes it in Dispose.</returns>
        /// <exception cref="ArgumentNullException">channel is null.</exception>
        /// <exception cref="ObjectDisposedException">The agent or the channel was disposed.</exception>
        public IDisposable ListenTo(NativeSharedFactChannel channel, IReadOnlyCollection<string> keys = null)
        {
            EnsureNotDisposed();
            if (channel == null)
            {
                throw new ArgumentNullException(nameof(channel));
            }

            var handle = channel.Handle;
            channel.BeforeListen();
            var accepted = keys == null ? null : new HashSet<string>(keys, StringComparer.Ordinal);
            var pointers = new List<IntPtr>();
            try
            {
                if (keys != null)
                {
                    foreach (var key in keys)
                    {
                        if (key != null)
                        {
                            pointers.Add(Utf8Pointer(key));
                        }
                    }
                }

                var status = HtnNative.AgentListen(_agent, handle, keys == null ? null : pointers.ToArray(), keys == null ? -1 : pointers.Count, out var id);
                ThrowIfFailed(status);
                var listener = new NativeFactListener(this, channel, id, accepted, channel.NextOrder());
                channel.Add(listener);
                _listeners.Add(listener);
                return listener;
            }
            finally
            {
                foreach (var pointer in pointers)
                {
                    Marshal.FreeHGlobal(pointer);
                }
            }
        }

        /// <summary>Replaces the root tasks; the next tick aborts the running action and replans.</summary>
        /// <param name="rootTasks">The new roots, in order; copied.</param>
        /// <exception cref="ArgumentNullException">rootTasks or an element is null.</exception>
        /// <exception cref="ArgumentException">A primitive or compound root is not in the native domain.</exception>
        /// <exception cref="InvalidOperationException">A reachable primitive has no registered action.</exception>
        /// <exception cref="ObjectDisposedException">The agent was disposed.</exception>
        public void SetRootTasks(IReadOnlyList<ITask> rootTasks)
        {
            EnsureNotDisposed();
            var roots = CheckedRoots(rootTasks);
            var nativeRoots = new List<NativeTaskRef>(roots.Length);
            Planner.ToNativeRoots(roots, nativeRoots, nameof(rootTasks));
            SyncActions();
            ThrowIfFailed(HtnNative.AgentSetRoots(_agent, ToNative(nativeRoots), nativeRoots.Count));
            _nativeRoots.Clear();
            _nativeRoots.AddRange(nativeRoots);
            _rootTasks = roots;
            _plan = null;
        }

        /// <summary>Asks for a replan from the roots on the next tick; clears a stop.</summary>
        /// <exception cref="ObjectDisposedException">The agent was disposed.</exception>
        public void RequestReplan()
        {
            EnsureNotDisposed();
            ThrowIfFailed(HtnNative.AgentRequestReplan(_agent));
        }

        /// <summary>Clears a stop; the next tick replans.</summary>
        /// <exception cref="ObjectDisposedException">The agent was disposed.</exception>
        public void Resume()
        {
            EnsureNotDisposed();
            ThrowIfFailed(HtnNative.AgentResume(_agent));
        }

        /// <summary>Aborts the running action and releases the agent's subscriptions and native handles.</summary>
        /// <remarks>An exception of the aborted action propagates and leaves the agent undisposed, as in the C# agent.</remarks>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            int status;
            BeginCall();
            try
            {
                status = HtnNative.AgentDispose(_agent);
            }
            finally
            {
                EndCall();
            }

            ThrowIfFailed(status);
            HtnNative.AgentGetInfo(_agent, out _finalInfo);
            foreach (var listener in _listeners.ToArray())
            {
                listener.Dispose();
            }

            _options.PlanningQueue?.Detach(this);
            Release();
            Planner.HasLiveAgent = false;
            _execution = null;
            _instance = null;
            _disposed = true;
        }

        /// <summary>Copies the changes of the C# blackboard since the last sync into the native one (C# to native boundary).</summary>
        internal void PushToNative()
        {
            if (_agent == IntPtr.Zero)
            {
                return;
            }

            var version = Blackboard.Version;
            if (version == _managedVersion)
            {
                return;
            }

            WriteNative();

            // A write of a key the native domain does not know still counts as a change, as the C# agent sees it.
            HtnNative.AgentNoteExternalChange(_agent);
            _managedVersion = version;
            _nativeVersion = _board.Version;
        }

        /// <summary>Copies the changes of the native blackboard since the last sync into the C# one (native to C# boundary).</summary>
        internal void PullToManaged()
        {
            if (_agent == IntPtr.Zero)
            {
                return;
            }

            var version = _board.Version;
            if (version == _nativeVersion)
            {
                return;
            }

            var writes = 0L;
            var written = -1;
            for (var key = 0; key < _keyNames.Length; key++)
            {
                if (!_board.TryGet(key, out var value))
                {
                    continue;
                }

                written = written < 0 ? key : written;
                if (!Blackboard.TryGetValue(_keyNames[key], out var current) || !current.Equals(value))
                {
                    Blackboard.Set(_keyNames[key], value);
                    writes++;
                }
            }

            // Every native write counts once in the C# version too (an effect writing an equal value included), so the
            // C# blackboard's Version moves as the C# agent moves it.
            for (var extra = version - _nativeVersion - writes; extra > 0 && written >= 0; extra--)
            {
                _board.TryGet(written, out var same);
                Blackboard.Set(_keyNames[written], same);
            }

            _nativeVersion = version;
            _managedVersion = Blackboard.Version;
        }

        /// <summary>Prepares a native call that reads the blackboard or plans (a tick, a queue frame, a dispose).</summary>
        internal void BeginCall()
        {
            _plan = null;
            PushToNative();
            Planner.BeginAgentCall(_rootTasks);
        }

        /// <summary>Ends a native call started by <see cref="BeginCall"/>.</summary>
        internal void EndCall()
        {
            Planner.EndAgentCall();
            PullToManaged();
            _plan = null;
        }

        /// <summary>Enters a callback from native code into C#.</summary>
        internal void EnterCallback()
        {
            _plan = null;
            PullToManaged();
        }

        /// <summary>Leaves a callback from native code into C#.</summary>
        internal void ExitCallback()
        {
            PushToNative();
        }

        /// <summary>Runs one phase of an action call (Rent, Start, Tick, End, Abort or Return); returns the status of a tick.</summary>
        internal int RunAction(ref HtnNativeActionCall call)
        {
            EnterCallback();
            try
            {
                Context.TickIndex = call.TickIndex;
                var actionId = _actionIds[call.Action];
                switch ((ActionPhase)call.Phase)
                {
                    case ActionPhase.Rent:
                        var instance = _pool.Rent(actionId) ?? throw new ArgumentNullException("action");
                        _instance = instance;
                        _execution = new NativeActionExecution(Planner.PrimitiveAt(call.Task), instance);
                        break;
                    case ActionPhase.Start:
                        _instance.OnStart(Context);
                        _execution.State = ActionExecutionState.Running;
                        break;
                    case ActionPhase.Tick:
                        if (_execution.State == ActionExecutionState.Ended || _execution.State == ActionExecutionState.Aborted)
                        {
                            throw new InvalidOperationException("Action '" + actionId + "' of task '" + _execution.Task.Id + "' has already ended.");
                        }

                        var status = _instance.Tick(Context);
                        if (status == TaskStatus.Running || status == TaskStatus.Success || status == TaskStatus.Failure)
                        {
                            _execution.LastStatus = status;
                        }

                        return (int)status;
                    case ActionPhase.End:
                        _execution.State = ActionExecutionState.Ended;
                        _instance.OnEnd(Context, (TaskStatus)call.Status);
                        break;
                    case ActionPhase.Abort:
                        _execution.State = ActionExecutionState.Aborted;
                        _instance.OnAbort(Context);
                        break;
                    default:
                        var returned = _instance;
                        _instance = null;
                        _pool.Return(actionId, returned);
                        break;
                }

                return (int)TaskStatus.Running;
            }
            finally
            {
                ExitCallback();
            }
        }

        /// <summary>Evaluates the goal on the C# blackboard (C# semantics, keys the native domain does not know included).</summary>
        internal bool EvaluateGoal()
        {
            // The native core refuses a change of the blackboard during the goal check, so nothing is pushed after it.
            EnterCallback();
            return _options.Goal.IsSatisfied(Blackboard);
        }

        /// <summary>Reads the authority once, as the C# agent does.</summary>
        internal bool ReadAuthority()
        {
            EnterCallback();
            try
            {
                return _options.Authority.HasAuthority;
            }
            finally
            {
                ExitCallback();
            }
        }

        /// <summary>Raises the C# event of a native agent event with the C# payload.</summary>
        internal void RaiseEvent(int kind, IntPtr payload)
        {
            EnterCallback();
            try
            {
                switch (kind)
                {
                    case TickedEvent:
                        _tickResult = Result(Marshal.PtrToStructure<HtnNativeTickResult>(payload));
                        Ticked.Invoke(_tickResult);
                        break;
                    case PlanChangedEvent:
                        OnPlanChanged(Marshal.PtrToStructure<HtnNativePlanChange>(payload));
                        break;
                    case StoppedEvent:
                        Stopped.Invoke((AgentStopReason)Marshal.ReadInt32(payload));
                        break;
                    default:
                        // The native snapshot holds only the keys the domain knows; the C# one, all of them.
                        BlackboardChanged.Invoke(Blackboard.Copy());
                        break;
                }
            }
            finally
            {
                ExitCallback();
            }
        }

        /// <summary>The exception of a failed native call made for this agent, from its sink or its error details.</summary>
        internal Exception Failure(int status, HtnNativeError error, string message)
        {
            var captured = _sink.Take();
            if (captured != null)
            {
                return captured;
            }

            switch ((HtnNativeStatus)status)
            {
                case HtnNativeStatus.UnknownTaskType:
                    return new UnknownTaskTypeException(_rootTasks[HtnNative.PlannerPlannedRoots(Planner.NativePlanner.Handle)]);
                case HtnNativeStatus.Reentrant when string.IsNullOrEmpty(message):
                    return new InvalidOperationException("NativeCoreAgent.Tick is not reentrant.");
                case HtnNativeStatus.InvalidOperation when string.IsNullOrEmpty(message):
                    return new ObjectDisposedException(nameof(NativeCoreAgent));
                default:
                    return NativeErrors.ForStatus(status, error, message, _native, null);
            }
        }

        /// <summary>Stops one native listener.</summary>
        internal void StopListening(NativeFactListener listener)
        {
            _listeners.Remove(listener);
            if (_agent != IntPtr.Zero)
            {
                HtnNative.AgentStopListening(_agent, listener.Id);
            }
        }

        private static ITask[] CheckedRoots(IReadOnlyList<ITask> rootTasks)
        {
            if (rootTasks == null)
            {
                throw new ArgumentNullException(nameof(rootTasks));
            }

            var roots = new ITask[rootTasks.Count];
            for (var i = 0; i < roots.Length; i++)
            {
                roots[i] = rootTasks[i] ?? throw new ArgumentNullException(nameof(rootTasks), "A root task is null");
            }

            return roots;
        }

        private static HtnNativeTaskRef[] ToNative(List<NativeTaskRef> roots)
        {
            var array = new HtnNativeTaskRef[roots.Count];
            for (var i = 0; i < array.Length; i++)
            {
                array[i] = roots[i].ToNative();
            }

            return array;
        }

        private static IntPtr Utf8Pointer(string text)
        {
            var bytes = NativeValues.Utf8(text);
            var pointer = Marshal.AllocHGlobal(bytes.Length);
            Marshal.Copy(bytes, 0, pointer, bytes.Length);
            return pointer;
        }

        private static void Rethrow(Exception exception)
        {
            ExceptionDispatchInfo.Capture(exception).Throw();
        }

        private void Create(ITask[] roots)
        {
            _board = new NativeWorldState(_native);
            _sink.Owner = this;
            _sink.Domain = _native;
            _sink.Outside = Blackboard;
            _sinkHandle = GCHandle.Alloc(_sink);
            _actionsHandle = HtnNative.ActionsCreate();
            _planHandle = HtnNative.ExecutablePlanCreate(_native.Retain());
            if (_actionsHandle == IntPtr.Zero || _planHandle == IntPtr.Zero)
            {
                throw new OutOfMemoryException("The native HTN core is out of memory.");
            }

            SyncActions();
            WriteNative();
            var nativeOptions = new HtnNativeAgentOptions
            {
                StallLimit = _options.StallLimit,
                ValidateOnlyWhenChanged = _options.ValidateOnlyWhenChanged ? 1 : 0,
                Goal = _options.Goal == null ? IntPtr.Zero : AgentCallbacks.GoalPointer,
                PlanningQueue = _options.PlanningQueue?.Handle ?? IntPtr.Zero,
                Authority = ReferenceEquals(_options.Authority, LocalAuthority.Instance) ? IntPtr.Zero : AgentCallbacks.AuthorityPointer,
            };
            var message = new byte[MessageCapacity];
            var status = HtnNative.AgentCreate(
                NativeValues.Utf8(Id),
                Planner.NativePlanner.Handle,
                _actionsHandle,
                _board.Handle,
                ToNative(_nativeRoots),
                _nativeRoots.Count,
                ref nativeOptions,
                GCHandle.ToIntPtr(_sinkHandle),
                out _agent,
                out var error,
                message,
                message.Length,
                out var length);
            if (status < 0)
            {
                _agent = IntPtr.Zero;
                var text = length > 0 && length < message.Length ? Encoding.UTF8.GetString(message, 0, length) : string.Empty;
                throw NativeErrors.ForStatus(status, error, text, _native, null);
            }

            _managedVersion = Blackboard.Version;
            _nativeVersion = _board.Version;
            ThrowIfFailed(
                HtnNative.AgentSubscribe(_agent, PlanChangedEvent, AgentCallbacks.EventPointer, IntPtr.Zero, out _subscriptions[PlanChangedEvent]));
        }

        // Writes every value of the C# blackboard whose key the native domain knows and whose native value differs.
        private void WriteNative()
        {
            for (var key = 0; key < _keyNames.Length; key++)
            {
                if (Blackboard.TryGetValue(_keyNames[key], out var value)
                    && (!_board.TryGet(key, out var current) || !current.Equals(value)))
                {
                    _board.Set(key, value);
                }
            }
        }

        private void Release()
        {
            if (_agent != IntPtr.Zero)
            {
                HtnNative.AgentDestroy(_agent);
                _agent = IntPtr.Zero;
            }

            if (_actionsHandle != IntPtr.Zero)
            {
                HtnNative.ActionsDestroy(_actionsHandle);
                _actionsHandle = IntPtr.Zero;
            }

            if (_planHandle != IntPtr.Zero)
            {
                HtnNative.ExecutablePlanDestroy(_planHandle);
                _planHandle = IntPtr.Zero;
                _native.Release();
            }

            _board?.Dispose();
            _board = null;
            if (_sinkHandle.IsAllocated)
            {
                _sinkHandle.Free();
            }

            _sink.Owner = null;
            _sink.Outside = null;
            _plan = null;
        }

        // Registers natively every action ID of the C# registry not registered yet, in registration order.
        private void SyncActions()
        {
            foreach (var actionId in _actions.ActionIds)
            {
                if (_registered.Contains(actionId))
                {
                    continue;
                }

                var status = HtnNative.ActionsAdd(_actionsHandle, NativeValues.Utf8(actionId), AgentCallbacks.ActionPointer, IntPtr.Zero, out var index);
                if (status < 0)
                {
                    HtnNative.ActionsLastError(_actionsHandle, out var error);
                    var handle = _actionsHandle;
                    var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                        => HtnNative.ActionsLastErrorMessage(handle, buffer, capacity, out length));
                    throw NativeErrors.ForStatus(status, error, message, _native, null);
                }

                _registered.Add(actionId);
                _actionIds.Add(actionId);
            }
        }

        private void SyncEvent(int kind, bool wanted)
        {
            if (wanted && _subscriptions[kind] == 0)
            {
                ThrowIfFailed(HtnNative.AgentSubscribe(_agent, kind, AgentCallbacks.EventPointer, IntPtr.Zero, out _subscriptions[kind]));
            }
            else if (!wanted && _subscriptions[kind] != 0)
            {
                HtnNative.AgentUnsubscribe(_agent, _subscriptions[kind]);
                _subscriptions[kind] = 0;
            }
        }

        private void ThrowIfFailed(int status)
        {
            if (status >= 0)
            {
                var captured = _sink.Take();
                if (captured != null)
                {
                    Rethrow(captured);
                }

                return;
            }

            var handle = _agent;
            HtnNative.AgentLastError(handle, out var error);
            var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.AgentLastErrorMessage(handle, buffer, capacity, out length));
            Rethrow(Failure(status, error, message));
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(NativeCoreAgent));
            }
        }

        private HtnNativeAgentInfo Info()
        {
            if (_agent == IntPtr.Zero)
            {
                return _finalInfo;
            }

            HtnNative.AgentGetInfo(_agent, out var info);
            return info;
        }

        private void OnPlanChanged(HtnNativePlanChange change)
        {
            var violation = Violation(change.Violation);
            var trigger = (ReplanTrigger)change.Trigger;
            var previous = ReadPlan(change.PreviousPlan);
            var next = ReadPlan(change.NewPlan);
            _tickReplan = new ReplanRecord(trigger, ReplanScope.Full, violation, null, 0, null, 0, previous.RemainingTasks, next.Tasks.Count);
            if (PlanChanged.HasSubscribers)
            {
                var unplanned = new ITask[change.UnplannedCount];
                Array.Copy(_rootTasks, _rootTasks.Length - unplanned.Length, unplanned, 0, unplanned.Length);
                PlanChanged.Invoke(new PlanChange(change.TickIndex, previous, next, trigger, violation, unplanned, _tickReplan));
            }
        }

        private AgentTickResult Result(HtnNativeTickResult raw)
        {
            ReplanTrigger? trigger = raw.Trigger < 0 ? null : (ReplanTrigger?)raw.Trigger;
            var message = raw.MessageLength > 0 ? Text(raw.Message, raw.MessageLength) : null;
            var result = new AgentTickResult(
                raw.TickIndex,
                raw.Task < 0 ? null : Planner.PrimitiveAt(raw.Task),
                raw.Status < 0 ? null : (TaskStatus?)raw.Status,
                trigger,
                trigger.HasValue ? Tasks(raw.Planned, raw.PlannedCount) : null,
                Tasks(raw.Remaining, raw.RemainingCount),
                Violation(raw.Violation),
                raw.AbortedTask < 0 ? null : Planner.PrimitiveAt(raw.AbortedTask),
                raw.StopReason < 0 ? null : (AgentStopReason?)raw.StopReason,
                message,
                raw.WaitingForPlanning != 0,
                raw.SkippedWithoutAuthority != 0);
            if (result.Replanned)
            {
                result.Replan = _tickReplan;

                // With the immediate policy the C# agent consults it once per unjustified method it replans for now.
                if (trigger == ReplanTrigger.UnjustifiedMethod && !_hadStored)
                {
                    result.PolicyOutcome = new ReplanPolicyOutcome(ReplanDecision.Replan, 1, ImmediatePolicyReason);
                }
            }

            return result;
        }

        // The C# violation held by a native validation handle, converted once per tick.
        private PlanViolation Violation(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
            {
                return null;
            }

            for (var i = 0; i < _violationHandles.Length; i++)
            {
                if (_violationHandles[i] == handle)
                {
                    return _violations[i];
                }
            }

            var native = NativePlanValidator.ReadViolation(_native, handle, Blackboard).Violation;
            var violation = native == null ? null : Planner.ToManaged(native);
            for (var i = 0; i < _violationHandles.Length; i++)
            {
                if (_violationHandles[i] == IntPtr.Zero)
                {
                    _violationHandles[i] = handle;
                    _violations[i] = violation;
                    break;
                }
            }

            return violation;
        }

        private IReadOnlyList<PrimitiveTask> Tasks(IntPtr items, int count)
        {
            var indices = new int[count];
            if (count > 0)
            {
                Marshal.Copy(items, indices, 0, count);
            }

            var tasks = new PrimitiveTask[count];
            for (var i = 0; i < count; i++)
            {
                tasks[i] = Planner.PrimitiveAt(indices[i]);
            }

            return new ReadOnlyCollection<PrimitiveTask>(tasks);
        }

        private string Text(IntPtr text, int length)
        {
            var bytes = new byte[length];
            Marshal.Copy(text, bytes, 0, length);
            return Encoding.UTF8.GetString(bytes);
        }

        // The C# plan of a native plan handle: its tasks, records and cursor.
        private ExecutablePlan ReadPlan(IntPtr handle)
        {
            HtnNative.ExecutablePlanCursor(handle, out var cursor);
            if (cursor.TaskCount == 0 && cursor.RecordCount == 0)
            {
                return ExecutablePlan.Empty;
            }

            var indices = new int[cursor.TaskCount];
            HtnNative.ExecutablePlanTasks(handle, indices, indices.Length, out _);
            var tasks = new PrimitiveTask[indices.Length];
            for (var i = 0; i < tasks.Length; i++)
            {
                tasks[i] = Planner.PrimitiveAt(indices[i]);
            }

            var records = new HtnNativeRecord[cursor.RecordCount];
            HtnNative.ExecutablePlanRecords(handle, records, records.Length, out _);
            var pool = new int[cursor.CandidateCount];
            HtnNative.ExecutablePlanCandidates(handle, pool, pool.Length, out _);
            return ExecutablePlan.WithCursor(tasks, Planner.Records(records, records.Length, pool), cursor.ExecutedCount, cursor.CurrentStarted != 0);
        }

        /// <summary>The phases of an action call (HTN_ACTION_*).</summary>
        private enum ActionPhase
        {
            Rent = 0,
            Start = 1,
            Tick = 2,
            End = 3,
            Abort = 4,
            Return = 5,
        }
    }
}
