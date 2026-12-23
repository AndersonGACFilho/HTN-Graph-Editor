namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.ExceptionServices;
    using System.Runtime.InteropServices;
    using HtnGraph.Events;
    using HtnGraph.Execution;

    /// <summary>
    /// The C# core's <see cref="PlanningQueue"/> API over one native queue (#68, ABI 8): defers the replans of the
    /// <see cref="NativeCoreAgent"/>s that use it beyond a per-frame budget to later frames; one queue per world.
    /// Call <see cref="ProcessFrame"/> once per frame before the world's agents tick. The native subscription of
    /// <see cref="FrameProcessed"/> exists while it has subscribers, checked at the start of each frame. Single owner;
    /// dispose it to release the native queue (its agents then plan immediately).
    /// </summary>
    public sealed class NativePlanningQueue : IDisposable
    {
        private const int FrameProcessedEvent = 4;

        private readonly Func<TimeSpan> _clock;
        private readonly PlanCallSink _sink = new PlanCallSink();
        private readonly List<NativeCoreAgent> _agents = new List<NativeCoreAgent>();
        private GCHandle _self;
        private IntPtr _handle;
        private long _subscription;

        /// <summary>Creates a queue.</summary>
        /// <param name="maxPlansPerFrame">Plans built per ProcessFrame call; at least 1.</param>
        /// <param name="maxMillisecondsPerFrame">Planning time per call after which the rest waits; 0 means no time limit.</param>
        /// <param name="clock">Monotonic clock; defaults to the native core's steady clock.</param>
        /// <exception cref="ArgumentOutOfRangeException">maxPlansPerFrame is below 1, or maxMillisecondsPerFrame is negative or NaN.</exception>
        public NativePlanningQueue(int maxPlansPerFrame = PlanningQueue.DefaultMaxPlansPerFrame, double maxMillisecondsPerFrame = 0, Func<TimeSpan> clock = null)
        {
            if (maxPlansPerFrame < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxPlansPerFrame), maxPlansPerFrame, "Must be at least 1.");
            }

            if (double.IsNaN(maxMillisecondsPerFrame) || maxMillisecondsPerFrame < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxMillisecondsPerFrame), maxMillisecondsPerFrame, "Must not be negative.");
            }

            _clock = clock;
            _sink.Owner = this;
            _self = GCHandle.Alloc(this);

            // The native core accepts only finite budgets: the largest one never stops a frame either, and keeps the
            // clock reads of a time budget, as an infinite C# budget does.
            _handle = HtnNative.QueueCreate(
                maxPlansPerFrame,
                double.IsPositiveInfinity(maxMillisecondsPerFrame) ? double.MaxValue : maxMillisecondsPerFrame,
                clock == null ? IntPtr.Zero : AgentCallbacks.ClockPointer,
                GCHandle.ToIntPtr(_self));
            if (_handle == IntPtr.Zero)
            {
                _self.Free();
                throw new OutOfMemoryException("The native HTN core is out of memory.");
            }
        }

        /// <summary>Agents waiting for a plan.</summary>
        public int PendingCount => _handle == IntPtr.Zero ? 0 : HtnNative.QueuePendingCount(_handle);

        /// <summary>Raised after each ProcessFrame with what it did.</summary>
        public HtnEvent<PlanningQueueFrame> FrameProcessed { get; } = new HtnEvent<PlanningQueueFrame>();

        /// <summary>The native handle.</summary>
        internal IntPtr Handle => _handle != IntPtr.Zero ? _handle : throw new ObjectDisposedException(nameof(NativePlanningQueue));

        /// <summary>Whether an agent is waiting.</summary>
        /// <param name="agent">The agent.</param>
        /// <returns>Whether it is queued.</returns>
        public bool IsQueued(NativeCoreAgent agent)
        {
            return agent != null && agent.IsAlive && _handle != IntPtr.Zero && HtnNative.QueueIsQueued(_handle, agent.Handle) == 1;
        }

        /// <summary>
        /// Builds plans for waiting agents in FIFO order within the budget, dropping agents stopped,
        /// disposed or without authority; always builds at least one plan when an agent is waiting.
        /// </summary>
        /// <returns>The number of plans built.</returns>
        /// <exception cref="ObjectDisposedException">The queue was disposed.</exception>
        /// <remarks>Exceptions of the planner, an agent's authority, the clock and FrameProcessed handlers propagate as from the C# queue.</remarks>
        public int ProcessFrame()
        {
            var handle = Handle;
            SyncBridge();
            var prepared = new List<NativeCoreAgent>();
            int status;
            int built;
            try
            {
                foreach (var agent in _agents)
                {
                    if (IsQueued(agent))
                    {
                        agent.BeginCall();
                        prepared.Add(agent);
                    }
                }

                status = HtnNative.QueueProcessFrame(handle, out built);
            }
            finally
            {
                foreach (var agent in prepared)
                {
                    agent.EndCall();
                }
            }

            var captured = _sink.Take();
            if (status < 0)
            {
                HtnNative.QueueLastError(handle, out var error);
                var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                    => HtnNative.QueueLastErrorMessage(handle, buffer, capacity, out length));
                var failed = HtnNative.QueueFailedAgent(handle);
                var agent = _agents.Find(candidate => candidate.Handle == failed && failed != IntPtr.Zero);
                var failure = agent != null ? agent.Failure(status, error, message) : captured ?? NativeErrors.ForStatus(status, error, message, null, null);
                ExceptionDispatchInfo.Capture(failure).Throw();
            }

            if (captured != null)
            {
                ExceptionDispatchInfo.Capture(captured).Throw();
            }

            return built;
        }

        /// <summary>Destroys the native queue; the agents that used it plan immediately from then on.</summary>
        public void Dispose()
        {
            if (_handle == IntPtr.Zero)
            {
                return;
            }

            HtnNative.QueueDestroy(_handle);
            _handle = IntPtr.Zero;
            _subscription = 0;
            _agents.Clear();
            _self.Free();
        }

        /// <summary>Records an agent that plans through the queue.</summary>
        internal void Attach(NativeCoreAgent agent)
        {
            _agents.Add(agent);
        }

        /// <summary>Forgets a disposed agent.</summary>
        internal void Detach(NativeCoreAgent agent)
        {
            _agents.Remove(agent);
        }

        /// <summary>Stores an exception of a callback the core gives no context (the clock, frame handlers).</summary>
        internal void Capture(Exception exception)
        {
            _sink.Capture(exception);
        }

        /// <summary>The clock's time in 100 ns ticks.</summary>
        internal long Now()
        {
            return _clock().Ticks;
        }

        /// <summary>Raises <see cref="FrameProcessed"/> from the native event.</summary>
        internal void OnFrameProcessed(HtnNativeQueueFrame frame)
        {
            FrameProcessed.Invoke(new PlanningQueueFrame(frame.PlansBuilt, frame.Deferred, TimeSpan.FromTicks(frame.ElapsedTicks)));
        }

        private void SyncBridge()
        {
            var wanted = FrameProcessed.HasSubscribers;
            if (wanted && _subscription == 0)
            {
                var status = HtnNative.QueueSubscribe(_handle, FrameProcessedEvent, AgentCallbacks.FramePointer, GCHandle.ToIntPtr(_self), out _subscription);
                if (status != (int)HtnNativeStatus.Ok)
                {
                    throw new OutOfMemoryException("The native HTN core could not subscribe to a queue event.");
                }
            }
            else if (!wanted && _subscription != 0)
            {
                HtnNative.QueueUnsubscribe(_handle, _subscription);
                _subscription = 0;
            }
        }
    }
}
