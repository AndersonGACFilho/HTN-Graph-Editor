namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.ExceptionServices;
    using System.Runtime.InteropServices;
    using HtnGraph.Events;
    using HtnGraph.Execution;
    using HtnGraph.World;

    /// <summary>
    /// The C# core's <see cref="SharedFactChannel"/> API over one native channel (#68, ABI 8): one per world, never
    /// static. The agents listening through <see cref="NativeCoreAgent.ListenTo"/> write facts into their native
    /// blackboards natively (unless filtered or already strictly equal); a key an agent's native domain does not
    /// know gets the same C# rule on its C# blackboard, at the agent's place among the subscribers. Around a raise,
    /// the listening agents' blackboards are synced, so <see cref="FactRaised"/> handlers and agents see what the C#
    /// core's would. The native subscription of <see cref="FactRaised"/> exists while it has subscribers, checked at
    /// the start of each raise. Raising never plans or ticks. Single owner; dispose it to release the native channel.
    /// </summary>
    public sealed class NativeSharedFactChannel : IDisposable
    {
        private const int FactRaisedEvent = 5;

        private readonly PlanCallSink _sink = new PlanCallSink();
        private readonly List<NativeFactListener> _listeners = new List<NativeFactListener>();
        private GCHandle _sinkHandle;
        private GCHandle _self;
        private IntPtr _handle;
        private long _subscription;
        private long _bridgeOrder;
        private long _nextOrder;
        private SharedFact _raising;
        private bool _bridgeApplied;

        /// <summary>Creates a channel.</summary>
        public NativeSharedFactChannel()
        {
            _handle = HtnNative.ChannelCreate();
            if (_handle == IntPtr.Zero)
            {
                throw new OutOfMemoryException("The native HTN core is out of memory.");
            }

            _sink.Owner = this;
            _sinkHandle = GCHandle.Alloc(_sink);
            _self = GCHandle.Alloc(this);
        }

        /// <summary>Raised for each fact, in raise order, on the thread that raises it.</summary>
        public HtnEvent<SharedFact> FactRaised { get; } = new HtnEvent<SharedFact>();

        /// <summary>The native handle.</summary>
        internal IntPtr Handle => _handle != IntPtr.Zero ? _handle : throw new ObjectDisposedException(nameof(NativeSharedFactChannel));

        /// <summary>Publishes a fact to every subscriber.</summary>
        /// <param name="key">World-state key.</param>
        /// <param name="value">Value written.</param>
        /// <exception cref="ArgumentNullException">key is null.</exception>
        /// <exception cref="ArgumentException">key is blank.</exception>
        /// <exception cref="ObjectDisposedException">The channel was disposed.</exception>
        public void Raise(string key, WorldValue value)
        {
            Raise(new SharedFact(key, value));
        }

        /// <summary>Publishes a fact to every subscriber.</summary>
        /// <param name="fact">The fact.</param>
        /// <exception cref="ArgumentNullException">The fact has no key (default value).</exception>
        /// <exception cref="ObjectDisposedException">The channel was disposed.</exception>
        /// <remarks>
        /// An exception of a FactRaised handler propagates; later subscribers are not called, as in the C# core. The
        /// handlers keep their place among the listening agents as of the last raise or ListenTo call.
        /// </remarks>
        public void Raise(SharedFact fact)
        {
            if (fact.Key == null)
            {
                throw new ArgumentNullException(nameof(fact), "The fact has no key");
            }

            var handle = Handle;
            SyncBridge();
            var listeners = _listeners.ToArray();
            foreach (var listener in listeners)
            {
                if (listener.IsActive)
                {
                    listener.Agent.PushToNative();
                }
            }

            var value = NativeValues.ToNative(fact.Value, 0);
            var text = fact.Value.Kind == WorldValueKind.String ? NativeValues.Utf8(fact.Value.AsString()) : null;
            var previous = _raising;
            var previousApplied = _bridgeApplied;
            _raising = fact;
            _bridgeApplied = false;
            int status;
            bool bridged;
            try
            {
                status = HtnNative.ChannelRaise(handle, NativeValues.Utf8(fact.Key), ref value, text, GCHandle.ToIntPtr(_sinkHandle));
            }
            finally
            {
                bridged = _bridgeApplied;
                _raising = previous;
                _bridgeApplied = previousApplied;
                foreach (var listener in listeners)
                {
                    if (listener.IsActive)
                    {
                        listener.Agent.PullToManaged();
                    }
                }
            }

            var captured = _sink.Take();
            if (status < 0)
            {
                if (captured != null)
                {
                    ExceptionDispatchInfo.Capture(captured).Throw();
                }

                HtnNative.ChannelLastError(handle, out var error);
                var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                    => HtnNative.ChannelLastErrorMessage(handle, buffer, capacity, out length));
                throw NativeErrors.ForStatus(status, error, message, null, null);
            }

            // The listeners after the bridge (or all of them when it did not run) write after the C# handlers.
            foreach (var listener in listeners)
            {
                if (!bridged || listener.Order > _bridgeOrder)
                {
                    ApplyUnknownKey(listener, fact);
                }
            }

            foreach (var listener in listeners)
            {
                if (listener.IsActive)
                {
                    listener.Agent.PushToNative();
                }
            }
        }

        /// <summary>Destroys the native channel; listening agents stop receiving its facts.</summary>
        public void Dispose()
        {
            if (_handle == IntPtr.Zero)
            {
                return;
            }

            HtnNative.ChannelDestroy(_handle);
            _handle = IntPtr.Zero;
            _subscription = 0;
            _sinkHandle.Free();
            _self.Free();
        }

        /// <summary>The position of the next native subscription on the channel.</summary>
        internal long NextOrder()
        {
            return ++_nextOrder;
        }

        /// <summary>
        /// Called before an agent starts listening: when <see cref="FactRaised"/> has subscribers now, its native
        /// subscription is made first, so the C# handlers keep their place before the new listener.
        /// </summary>
        internal void BeforeListen()
        {
            SyncBridge();
        }

        /// <summary>Adds a listener of an agent.</summary>
        internal void Add(NativeFactListener listener)
        {
            _listeners.Add(listener);
        }

        /// <summary>Removes a listener of an agent.</summary>
        internal void Remove(NativeFactListener listener)
        {
            _listeners.Remove(listener);
        }

        /// <summary>
        /// Raises <see cref="FactRaised"/> from the native fact-raised event: the listeners before the bridge already
        /// wrote natively, so their C# blackboards are brought up to date (and their unknown keys written) first, and
        /// whatever the handlers write reaches the native blackboards before the later listeners run.
        /// </summary>
        internal void OnFactRaised()
        {
            var fact = _raising;
            var listeners = _listeners.ToArray();
            _bridgeApplied = true;
            foreach (var listener in listeners)
            {
                if (listener.Order < _bridgeOrder && listener.IsActive)
                {
                    listener.Agent.PullToManaged();
                    ApplyUnknownKey(listener, fact);
                }
            }

            try
            {
                FactRaised.Invoke(fact);
            }
            finally
            {
                foreach (var listener in listeners)
                {
                    if (listener.IsActive)
                    {
                        listener.Agent.PushToNative();
                    }
                }
            }
        }

        // The C# rule of HtnAgent.ListenTo for a key the agent's native domain does not know.
        private static void ApplyUnknownKey(NativeFactListener listener, SharedFact fact)
        {
            if (!listener.IsActive || listener.Agent.NativeDomain.TryGetKey(fact.Key, out _))
            {
                return;
            }

            if (listener.Accepted != null && !listener.Accepted.Contains(fact.Key))
            {
                return;
            }

            var blackboard = listener.Agent.Blackboard;
            if (blackboard.TryGetValue(fact.Key, out var current) && current.Equals(fact.Value))
            {
                return;
            }

            blackboard.Set(fact.Key, fact.Value);
        }

        private void SyncBridge()
        {
            var wanted = FactRaised.HasSubscribers;
            if (wanted && _subscription == 0)
            {
                var status = HtnNative.ChannelSubscribe(_handle, FactRaisedEvent, AgentCallbacks.FactPointer, GCHandle.ToIntPtr(_self), out _subscription);
                if (status != (int)HtnNativeStatus.Ok)
                {
                    throw new OutOfMemoryException("The native HTN core could not subscribe to a channel event.");
                }

                _bridgeOrder = NextOrder();
            }
            else if (!wanted && _subscription != 0)
            {
                HtnNative.ChannelUnsubscribe(_handle, _subscription);
                _subscription = 0;
            }
        }
    }
}
