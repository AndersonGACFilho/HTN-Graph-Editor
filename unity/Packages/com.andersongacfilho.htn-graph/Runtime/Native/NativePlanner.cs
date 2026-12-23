namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.ExceptionServices;
    using System.Runtime.InteropServices;

    /// <summary>
    /// The native core's planner on native indices (#65): it orders methods with a native strategy
    /// (depth-first by default) and keeps each record's candidates and failed methods. Creating it builds
    /// the domain when it is not built yet. Single owner: one plan call at a time; its buffers are reused
    /// between calls. <see cref="NativeCorePlanner"/> offers the C# core's Planner API over it.
    /// </summary>
    public sealed class NativePlanner : IDisposable
    {
        private const int InitialRootCapacity = 4;
        private const int InitialCandidateCapacity = 32;

        private readonly NativeDomain _domain;
        private readonly PlanCallSink _sink = new PlanCallSink();
        private readonly List<int> _tasks = new List<int>();
        private readonly List<NativeDecomposition> _records = new List<NativeDecomposition>();
        private GCHandle _sinkHandle;
        private IntPtr _handle;
        private HtnNativeTaskRef[] _roots = new HtnNativeTaskRef[InitialRootCapacity];
        private int[] _taskBuffer = new int[32];
        private HtnNativeRecord[] _recordBuffer = new HtnNativeRecord[16];
        private int[] _candidateBuffer = new int[InitialCandidateCapacity];
        private bool _planning;

        /// <summary>Creates a planner for <paramref name="domain"/>.</summary>
        /// <param name="domain">The domain to plan in.</param>
        /// <param name="maxDepth">Depth limit in [1, 1024]; compounds at this depth or deeper fail.</param>
        public NativePlanner(NativeDomain domain, int maxDepth = HtnNative.DefaultMaxDepth)
            : this(domain, null, maxDepth)
        {
        }

        /// <summary>Creates a planner for <paramref name="domain"/> ordering methods with <paramref name="strategy"/>.</summary>
        /// <param name="domain">The domain to plan in.</param>
        /// <param name="strategy">The strategy, or null for depth-first; it must outlive the planner and serve it alone.</param>
        /// <param name="maxDepth">Depth limit in [1, 1024]; compounds at this depth or deeper fail.</param>
        public NativePlanner(NativeDomain domain, NativeStrategy strategy, int maxDepth = HtnNative.DefaultMaxDepth)
        {
            _domain = domain ?? throw new ArgumentNullException(nameof(domain));
            if (maxDepth < 1 || maxDepth > 1024)
            {
                throw new ArgumentOutOfRangeException(nameof(maxDepth), maxDepth, "MaxDepth must lie in [1, 1024], got " + maxDepth + ".");
            }

            Strategy = strategy;
            _handle = HtnNative.PlannerCreate(domain.Retain(), strategy == null ? IntPtr.Zero : strategy.Handle, maxDepth);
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

        /// <summary>The strategy that orders methods; null for depth-first.</summary>
        public NativeStrategy Strategy { get; }

        /// <summary>The domain the planner plans in.</summary>
        public NativeDomain Domain => _domain;

        /// <summary>The native handle.</summary>
        internal IntPtr Handle => Live();

        /// <summary>The call context of this planner's plan calls (its sink), passed to every callback.</summary>
        internal IntPtr Context => GCHandle.ToIntPtr(_sinkHandle);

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
            var status = PlanCore(state, roots, out var failure);
            if (status == (int)HtnNativeStatus.UnknownTaskType)
            {
                throw new ArgumentException("Root " + PlannedRoots + " is neither a primitive nor a compound of the domain.", nameof(roots));
            }

            if (failure != null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }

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

        /// <summary>
        /// Plans and returns the native status: on success the result is read; on failure the result is
        /// emptied (PlannedRoots keeps the position of the root the call failed in) and
        /// <paramref name="failure"/> is the exception to throw (the one a callback caught, unchanged), except
        /// for UnknownTaskType, which the caller words.
        /// </summary>
        internal int PlanCore(NativeWorldState state, IReadOnlyList<NativeTaskRef> roots, out Exception failure, HtnGraph.World.IReadOnlyWorldState outside = null)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (roots == null)
            {
                throw new ArgumentNullException(nameof(roots));
            }

            failure = null;
            var handle = Live();
            if (_planning)
            {
                // Checked before the buffers below, which the running call still uses.
                throw new InvalidOperationException(NativeErrors.ReentrantMessage);
            }

            if (_roots.Length < roots.Count)
            {
                _roots = new HtnNativeTaskRef[roots.Count];
            }

            for (var i = 0; i < roots.Count; i++)
            {
                _roots[i] = roots[i].ToNative();
            }

            int status;
            _sink.Domain = _domain;
            _sink.Outside = outside;
            _planning = true;
            try
            {
                status = HtnNative.Plan(handle, state.Handle, _roots, roots.Count, GCHandle.ToIntPtr(_sinkHandle));
            }
            finally
            {
                _sink.Domain = null;
                _sink.Outside = null;
                _planning = false;
            }

            var captured = _sink.Take();
            if (status >= 0)
            {
                ReadResult(handle);
                return status;
            }

            _tasks.Clear();
            _records.Clear();
            PlannedRoots = HtnNative.PlannerPlannedRoots(handle);
            if (status == (int)HtnNativeStatus.UnknownTaskType)
            {
                return status;
            }

            HtnNative.PlannerLastError(handle, out var error);
            var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.PlannerLastErrorMessage(handle, buffer, capacity, out length));
            failure = NativeErrors.ForStatus(status, error, message, _domain, captured);
            return status;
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

            var recordCount = count;
            while (HtnNative.PlannerCandidates(handle, _candidateBuffer, _candidateBuffer.Length, out count) == (int)HtnNativeStatus.Capacity)
            {
                _candidateBuffer = new int[count];
            }

            _records.Clear();
            for (var i = 0; i < recordCount; i++)
            {
                var r = _recordBuffer[i];
                var candidates = new int[r.CandidateCount];
                Array.Copy(_candidateBuffer, r.CandidateStart, candidates, 0, r.CandidateCount);
                _records.Add(new NativeDecomposition(r.Method, r.Compound, r.Start, r.End, r.Depth, candidates, r.FailedCount));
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
