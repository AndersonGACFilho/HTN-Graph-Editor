namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.ExceptionServices;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Depth-first planner in the native core. Creating it builds the domain when it is not built yet.
    /// Single owner: one plan call at a time; its buffers are reused between calls.
    /// </summary>
    public sealed class NativePlanner : IDisposable
    {
        private const int InitialRootCapacity = 4;

        private readonly NativeDomain _domain;
        private readonly PlanCallSink _sink = new PlanCallSink();
        private readonly List<int> _tasks = new List<int>();
        private readonly List<NativeDecomposition> _records = new List<NativeDecomposition>();
        private GCHandle _sinkHandle;
        private IntPtr _handle;
        private HtnNativeTaskRef[] _roots = new HtnNativeTaskRef[InitialRootCapacity];
        private int[] _taskBuffer = new int[32];
        private HtnNativeRecord[] _recordBuffer = new HtnNativeRecord[16];

        /// <summary>Creates a planner for <paramref name="domain"/>.</summary>
        /// <param name="domain">The domain to plan in.</param>
        /// <param name="maxDepth">Depth limit in [1, 1024]; compounds at this depth or deeper fail.</param>
        public NativePlanner(NativeDomain domain, int maxDepth = HtnNative.DefaultMaxDepth)
        {
            _domain = domain ?? throw new ArgumentNullException(nameof(domain));
            if (maxDepth < 1 || maxDepth > 1024)
            {
                throw new ArgumentOutOfRangeException(nameof(maxDepth), maxDepth, "The depth limit lies in [1, 1024].");
            }

            _handle = HtnNative.PlannerCreate(domain.Retain(), maxDepth);
            if (_handle == IntPtr.Zero)
            {
                domain.Release();
                throw new OutOfMemoryException("The native HTN core is out of memory.");
            }

            _sinkHandle = GCHandle.Alloc(_sink);
        }

        /// <summary>Primitive indices of the last plan call, in order (<see cref="NativeDomain.PrimitiveId"/> names them).</summary>
        public IReadOnlyList<int> Tasks => _tasks;

        /// <summary>Decomposition records of the last plan call, inner methods first.</summary>
        public IReadOnlyList<NativeDecomposition> Records => _records;

        /// <summary>Number of roots the last plan call planned.</summary>
        public int PlannedRoots { get; private set; }

        /// <summary>
        /// Plans <paramref name="roots"/> in order from a copy of <paramref name="state"/>, which is
        /// never written. When a root fails, planning stops and the result keeps the planned prefix.
        /// </summary>
        /// <param name="state">The state to plan from.</param>
        /// <param name="roots">Root tasks (compounds or primitives).</param>
        /// <returns>True when every root planned.</returns>
        /// <exception cref="MissingWorldKeyException">Arithmetic on a missing key without a default.</exception>
        /// <exception cref="WorldValueException">An operator received a value kind it does not accept.</exception>
        /// <exception cref="OverflowException">An Int result does not fit in 64 bits.</exception>
        /// <exception cref="InvalidOperationException">Called from inside this planner's own plan call.</exception>
        /// <remarks>An exception thrown by free logic is rethrown unchanged.</remarks>
        public bool Plan(NativeWorldState state, IReadOnlyList<NativeTaskRef> roots)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (roots == null)
            {
                throw new ArgumentNullException(nameof(roots));
            }

            var handle = Live();
            if (_roots.Length < roots.Count)
            {
                _roots = new HtnNativeTaskRef[roots.Count];
            }

            for (var i = 0; i < roots.Count; i++)
            {
                _roots[i] = roots[i].ToNative();
            }

            var status = HtnNative.Plan(handle, state.Handle, _roots, roots.Count, GCHandle.ToIntPtr(_sinkHandle));
            var captured = _sink.Take();
            if (status < 0)
            {
                _tasks.Clear();
                _records.Clear();
                PlannedRoots = 0;
                HtnNative.PlannerLastError(handle, out var error);
                var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                    => HtnNative.PlannerLastErrorMessage(handle, buffer, capacity, out length));
                var exception = NativeErrors.ForStatus(status, error, message, _domain, captured);
                if (exception == captured)
                {
                    ExceptionDispatchInfo.Capture(captured).Throw();
                }

                throw exception;
            }

            ReadResult(handle);
            return status == (int)HtnNativeStatus.Ok;
        }

        /// <summary>Destroys the native planner.</summary>
        public void Dispose()
        {
            if (_handle == IntPtr.Zero)
            {
                return;
            }

            HtnNative.PlannerDestroy(_handle);
            _handle = IntPtr.Zero;
            _sinkHandle.Free();
            _domain.Release();
        }

        private void ReadResult(IntPtr handle)
        {
            PlannedRoots = HtnNative.PlannerPlannedRoots(handle);
            int count;
            while (HtnNative.PlannerTasks(handle, _taskBuffer, _taskBuffer.Length, out count) == (int)HtnNativeStatus.Capacity)
            {
                _taskBuffer = new int[count];
            }

            _tasks.Clear();
            for (var i = 0; i < count; i++)
            {
                _tasks.Add(_taskBuffer[i]);
            }

            while (HtnNative.PlannerRecords(handle, _recordBuffer, _recordBuffer.Length, out count) == (int)HtnNativeStatus.Capacity)
            {
                _recordBuffer = new HtnNativeRecord[count];
            }

            _records.Clear();
            for (var i = 0; i < count; i++)
            {
                var r = _recordBuffer[i];
                _records.Add(new NativeDecomposition(r.Method, r.Compound, r.Start, r.End, r.Depth));
            }
        }

        private IntPtr Live()
        {
            if (_handle == IntPtr.Zero)
            {
                throw new ObjectDisposedException(nameof(NativePlanner));
            }

            return _handle;
        }
    }
}
