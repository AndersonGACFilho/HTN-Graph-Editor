namespace HtnGraph.Native
{
    using System;
    using HtnGraph.Planning;

    /// <summary>
    /// The native core's planning cost recorder (C# <see cref="PlanningCostRecorder"/>, #65): sums the
    /// plan-built and plan-decided events of the native planners it is attached to, natively, with no managed
    /// payload. Single owner; dispose it to detach it everywhere.
    /// </summary>
    public sealed class NativePlanningCostRecorder : IDisposable
    {
        private IntPtr _handle;

        /// <summary>Creates a recorder attached to no planner.</summary>
        /// <exception cref="OutOfMemoryException">The native side could not allocate it.</exception>
        public NativePlanningCostRecorder()
        {
            _handle = HtnNative.CostRecorderCreate();
            if (_handle == IntPtr.Zero)
            {
                throw new OutOfMemoryException("The native HTN core is out of memory.");
            }
        }

        /// <summary>The C# core's one-line text of a cost, formatted by the native core.</summary>
        /// <param name="cost">The cost.</param>
        /// <returns>The text, equal to <see cref="PlanningCost.ToString"/>.</returns>
        /// <exception cref="ArgumentNullException">cost is null.</exception>
        public static string Format(PlanningCost cost)
        {
            if (cost == null)
            {
                throw new ArgumentNullException(nameof(cost));
            }

            var native = new HtnNativePlanningCost
            {
                TotalDurationTicks = cost.TotalDuration.Ticks,
                PlansBuilt = cost.PlansBuilt,
                Replans = cost.Replans,
                FeasibleMethods = cost.FeasibleMethods,
                TriedMethods = cost.TriedMethods,
                Backtracks = cost.Backtracks,
                MaxDepth = cost.MaxDepth,
                Decisions = cost.Decisions,
            };
            return NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.PlanningCostTextUtf8(ref native, buffer, capacity, out length));
        }

        /// <summary>Attaches the recorder to a native planner; disposing the result detaches it.</summary>
        /// <param name="planner">The planner; it may be disposed first.</param>
        /// <returns>A handle removing both subscriptions.</returns>
        /// <exception cref="ArgumentNullException">planner is null.</exception>
        public IDisposable Attach(NativePlanner planner)
        {
            if (planner == null)
            {
                throw new ArgumentNullException(nameof(planner));
            }

            var handle = Live();
            if (HtnNative.CostRecorderAttach(handle, planner.Handle, out var attachment) != (int)HtnNativeStatus.Ok)
            {
                throw new OutOfMemoryException("The native HTN core could not attach the recorder.");
            }

            return new Attachment(this, attachment);
        }

        /// <summary>Attaches the recorder to the native planner of a <see cref="NativeCorePlanner"/>.</summary>
        /// <param name="planner">The planner.</param>
        /// <returns>A handle removing both subscriptions.</returns>
        /// <exception cref="ArgumentNullException">planner is null.</exception>
        public IDisposable Attach(NativeCorePlanner planner)
        {
            return Attach((planner ?? throw new ArgumentNullException(nameof(planner))).NativePlanner);
        }

        /// <summary>Forgets everything recorded.</summary>
        public void Reset()
        {
            HtnNative.CostRecorderReset(Live());
        }

        /// <summary>Returns the cost summed so far.</summary>
        /// <returns>The cost.</returns>
        public PlanningCost Snapshot()
        {
            HtnNative.CostRecorderSnapshot(Live(), out var cost);
            return new PlanningCost(
                cost.PlansBuilt,
                TimeSpan.FromTicks(cost.TotalDurationTicks),
                cost.FeasibleMethods,
                cost.TriedMethods,
                cost.Backtracks,
                cost.MaxDepth,
                cost.Decisions);
        }

        /// <summary>Destroys the native recorder, detaching it from every planner.</summary>
        public void Dispose()
        {
            if (_handle == IntPtr.Zero)
            {
                return;
            }

            HtnNative.CostRecorderDestroy(_handle);
            _handle = IntPtr.Zero;
        }

        private IntPtr Live()
        {
            return _handle != IntPtr.Zero ? _handle : throw new ObjectDisposedException(nameof(NativePlanningCostRecorder));
        }

        private sealed class Attachment : IDisposable
        {
            private NativePlanningCostRecorder _recorder;
            private readonly long _id;

            public Attachment(NativePlanningCostRecorder recorder, long id)
            {
                _recorder = recorder;
                _id = id;
            }

            public void Dispose()
            {
                if (_recorder != null && _recorder._handle != IntPtr.Zero)
                {
                    HtnNative.CostRecorderDetach(_recorder._handle, _id);
                }

                _recorder = null;
            }
        }
    }
}
