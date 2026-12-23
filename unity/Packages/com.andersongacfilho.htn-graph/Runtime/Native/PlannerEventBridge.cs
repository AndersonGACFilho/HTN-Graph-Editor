namespace HtnGraph.Native
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Subscribes a native planner's events to managed handlers only while they are wanted (ABI 6): a planner
    /// adapter calls <see cref="Sync"/> at the start of each plan call with the subscriber presence of its
    /// managed events, which is when the native core reads its own, so payloads are built natively and
    /// converted only for events that have managed subscribers.
    /// </summary>
    internal abstract class PlannerEventBridge : IDisposable
    {
        /// <summary>The plan-built event.</summary>
        public const int PlanBuilt = 0;

        /// <summary>The plan-decided event.</summary>
        public const int PlanDecided = 1;

        /// <summary>The trace event.</summary>
        public const int TraceRecorded = 2;

        private const int Kinds = 3;

        private readonly long[] _subscriptions = new long[Kinds];
        private IntPtr _planner;
        private GCHandle _self;

        /// <summary>Binds the bridge to a native planner handle, which must outlive it or be detached by Dispose.</summary>
        protected PlannerEventBridge(IntPtr planner)
        {
            _planner = planner;
            _self = GCHandle.Alloc(this);
        }

        /// <summary>Subscribes or unsubscribes one event natively so that it matches <paramref name="wanted"/>.</summary>
        /// <param name="kind">The event kind.</param>
        /// <param name="wanted">Whether the managed event has subscribers.</param>
        public void Sync(int kind, bool wanted)
        {
            if (wanted && _subscriptions[kind] == 0)
            {
                var status = HtnNative.PlannerSubscribe(_planner, kind, PlannerEventCallbacks.RaisePointer, GCHandle.ToIntPtr(_self), out var id);
                if (status != (int)HtnNativeStatus.Ok)
                {
                    throw new OutOfMemoryException("The native HTN core could not subscribe to a planner event.");
                }

                _subscriptions[kind] = id;
            }
            else if (!wanted && _subscriptions[kind] != 0)
            {
                HtnNative.PlannerUnsubscribe(_planner, _subscriptions[kind]);
                _subscriptions[kind] = 0;
            }
        }

        /// <summary>Whether an event is subscribed natively.</summary>
        public bool IsSubscribed(int kind)
        {
            return _subscriptions[kind] != 0;
        }

        /// <summary>Converts one native payload and raises the managed event; exceptions go back to the native call.</summary>
        /// <param name="kind">The event kind.</param>
        /// <param name="payload">The payload view, valid during the call only.</param>
        public abstract void Raise(int kind, IntPtr payload);

        /// <summary>Removes the native subscriptions and frees the handle the native core calls back with.</summary>
        public void Dispose()
        {
            if (_planner == IntPtr.Zero)
            {
                return;
            }

            for (var kind = 0; kind < Kinds; kind++)
            {
                Sync(kind, false);
            }

            _planner = IntPtr.Zero;
            _self.Free();
        }
    }
}
