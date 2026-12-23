namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;

    /// <summary>
    /// The native core's executable plan (#19, ABI 7) on native indices, with the C# core's
    /// <c>ExecutablePlan</c> API: the planned primitives, their decomposition records and a cursor. Immutable:
    /// <see cref="Advance"/> and <see cref="StartCurrent"/> return new plans that share the native tasks and
    /// records (nothing is copied). Each plan owns a native handle: dispose it before its domain.
    /// </summary>
    public sealed class NativeExecutablePlan : IDisposable
    {
        private static readonly int[] NoTasks = Array.Empty<int>();

        private readonly NativeDomain _domain;
        private readonly IReadOnlyList<int> _tasks;
        private readonly IReadOnlyList<NativeDecomposition> _decompositions;
        private readonly int[] _pool;
        private IntPtr _handle;

        /// <summary>Creates the empty plan of <paramref name="domain"/> (C# <c>ExecutablePlan.Empty</c>): no tasks, complete.</summary>
        /// <param name="domain">The domain; built when it is not built yet.</param>
        /// <exception cref="ArgumentNullException">domain is null.</exception>
        public NativeExecutablePlan(NativeDomain domain)
            : this(domain, HtnNative.ExecutablePlanCreate(domain?.Retain() ?? throw new ArgumentNullException(nameof(domain))))
        {
            _tasks = new ReadOnlyCollection<int>(NoTasks);
            _decompositions = new ReadOnlyCollection<NativeDecomposition>(Array.Empty<NativeDecomposition>());
            _pool = NoTasks;
        }

        /// <summary>Creates a plan whose cursor is at the first task and has not started.</summary>
        /// <param name="domain">The domain the indices belong to.</param>
        /// <param name="tasks">Primitive ids, in execution order.</param>
        /// <param name="decompositions">The records with absolute spans and their candidates.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A record's span ends beyond the tasks (the C# message).</exception>
        /// <exception cref="ArgumentException">An index is outside the domain.</exception>
        public NativeExecutablePlan(NativeDomain domain, IReadOnlyList<int> tasks, IReadOnlyList<NativeDecomposition> decompositions)
            : this(domain)
        {
            if (tasks == null || decompositions == null)
            {
                Dispose();
                throw new ArgumentNullException(tasks == null ? nameof(tasks) : nameof(decompositions));
            }

            var taskArray = new int[tasks.Count];
            for (var i = 0; i < taskArray.Length; i++)
            {
                taskArray[i] = tasks[i];
            }

            var candidates = new List<int>();
            var records = new HtnNativeRecord[decompositions.Count];
            for (var i = 0; i < records.Length; i++)
            {
                var d = decompositions[i];
                records[i] = new HtnNativeRecord
                {
                    Method = d.Method,
                    Compound = d.Compound,
                    Start = d.Start,
                    End = d.End,
                    Depth = d.Depth,
                    CandidateStart = candidates.Count,
                    CandidateCount = d.Candidates.Count,
                    FailedCount = d.FailedCount,
                };
                candidates.AddRange(d.Candidates);
            }

            var status = HtnNative.ExecutablePlanAssign(_handle, taskArray, taskArray.Length, records, records.Length, candidates.ToArray(), candidates.Count);
            if (status < 0)
            {
                var failure = LastError(status);
                Dispose();
                throw failure;
            }

            _tasks = new ReadOnlyCollection<int>(taskArray);
            _pool = ReadPool(_handle);
            _decompositions = ReadRecords(_handle, _pool);
            ReadCursor();
        }

        private NativeExecutablePlan(NativeDomain domain, IntPtr handle)
        {
            _domain = domain;
            _handle = handle;
            if (_handle == IntPtr.Zero)
            {
                domain.Release();
                throw new OutOfMemoryException("The native HTN core is out of memory.");
            }
        }

        private NativeExecutablePlan(NativeExecutablePlan source, IntPtr handle)
            : this(source._domain, handle)
        {
            _tasks = source._tasks;
            _decompositions = source._decompositions;
            _pool = source._pool;
        }

        // Takes over the handle (and its domain reference) of a freshly assigned plan.
        private NativeExecutablePlan(NativeExecutablePlan empty)
            : this(empty._domain, empty._handle)
        {
            empty._handle = IntPtr.Zero;
            _tasks = ReadTasks(_handle);
            _pool = ReadPool(_handle);
            _decompositions = ReadRecords(_handle, _pool);
            ReadCursor();
        }

        /// <summary>The domain the plan's indices belong to.</summary>
        public NativeDomain Domain => _domain;

        /// <summary>Every task of the plan (primitive ids), executed ones included.</summary>
        public IReadOnlyList<int> Tasks => _tasks;

        /// <summary>Records as produced by the planner, with absolute spans.</summary>
        public IReadOnlyList<NativeDecomposition> Decompositions => _decompositions;

        /// <summary>Number of tasks that already succeeded; the cursor.</summary>
        public int ExecutedCount { get; private set; }

        /// <summary>Whether the task at the cursor has started running.</summary>
        public bool CurrentStarted { get; private set; }

        /// <summary>True when every task has been executed (or the plan is empty).</summary>
        public bool IsComplete => ExecutedCount >= _tasks.Count;

        /// <summary>The primitive id at the cursor, or -1 when the plan is complete.</summary>
        public int Current { get; private set; } = -1;

        /// <summary>Tasks not yet executed, starting with the current one.</summary>
        public IReadOnlyList<int> RemainingTasks
        {
            get
            {
                var remaining = new int[Math.Max(_tasks.Count - ExecutedCount, 0)];
                for (var i = 0; i < remaining.Length; i++)
                {
                    remaining[i] = _tasks[ExecutedCount + i];
                }

                return remaining;
            }
        }

        /// <summary>Records still relevant to the remaining tasks, rebased on them and flagged as opened or not (read from the native core).</summary>
        public IReadOnlyList<NativeDecomposition> RemainingDecompositions
        {
            get
            {
                var handle = Handle;
                var records = new HtnNativeRecord[_decompositions.Count];
                var opened = new int[records.Length];
                HtnNative.ExecutablePlanRemainingRecords(handle, records, opened, records.Length, out var count);
                var remaining = new List<NativeDecomposition>(count);
                for (var i = 0; i < count; i++)
                {
                    var r = records[i];
                    remaining.Add(new NativeDecomposition(r.Method, r.Compound, r.Start, r.End, r.Depth, Candidates(_pool, r), r.FailedCount, opened[i] != 0));
                }

                return remaining;
            }
        }

        /// <summary>The native handle.</summary>
        internal IntPtr Handle => _handle != IntPtr.Zero ? _handle : throw new ObjectDisposedException(nameof(NativeExecutablePlan));

        /// <summary>Creates the plan of the planner's last plan call (C# <c>ExecutablePlan.FromResult</c>).</summary>
        /// <param name="planner">The planner.</param>
        /// <returns>The plan at cursor 0; dispose it before the domain.</returns>
        /// <exception cref="ArgumentNullException">planner is null.</exception>
        public static NativeExecutablePlan FromPlanner(NativePlanner planner)
        {
            if (planner == null)
            {
                throw new ArgumentNullException(nameof(planner));
            }

            var plan = new NativeExecutablePlan(planner.Domain);
            var status = HtnNative.ExecutablePlanAssignPlanner(plan._handle, planner.Handle);
            if (status < 0)
            {
                var failure = plan.LastError(status);
                plan.Dispose();
                throw failure;
            }

            return new NativeExecutablePlan(plan);
        }

        /// <summary>Returns the plan with the current task executed and the next one not started.</summary>
        /// <returns>The advanced plan; dispose it before the domain.</returns>
        /// <exception cref="InvalidOperationException">The plan is complete.</exception>
        public NativeExecutablePlan Advance()
        {
            return Moved(HtnNative.ExecutablePlanAdvance);
        }

        /// <summary>Returns the plan with the current task marked as running (an equal plan when it already runs).</summary>
        /// <returns>The started plan; dispose it before the domain.</returns>
        /// <exception cref="InvalidOperationException">The plan is complete.</exception>
        public NativeExecutablePlan StartCurrent()
        {
            return Moved(HtnNative.ExecutablePlanStartCurrent);
        }

        /// <summary>Whether execution has entered the span of a record of this plan (absolute indices).</summary>
        /// <param name="decomposition">A record of this plan.</param>
        /// <returns>Whether its method is opened.</returns>
        public bool IsOpened(NativeDecomposition decomposition)
        {
            var record = new HtnNativeRecord { Method = decomposition.Method, Compound = decomposition.Compound, Start = decomposition.Start, End = decomposition.End, Depth = decomposition.Depth };
            HtnNative.ExecutablePlanIsOpened(Handle, ref record, out var opened);
            return opened != 0;
        }

        /// <summary>Destroys the native handle; the plans it was advanced from or to keep their own.</summary>
        public void Dispose()
        {
            if (_handle == IntPtr.Zero)
            {
                return;
            }

            HtnNative.ExecutablePlanDestroy(_handle);
            _handle = IntPtr.Zero;
            _domain.Release();
        }

        private static IReadOnlyList<int> ReadTasks(IntPtr handle)
        {
            HtnNative.ExecutablePlanCursor(handle, out var cursor);
            var tasks = new int[cursor.TaskCount];
            HtnNative.ExecutablePlanTasks(handle, tasks, tasks.Length, out _);
            return new ReadOnlyCollection<int>(tasks);
        }

        private static int[] ReadPool(IntPtr handle)
        {
            HtnNative.ExecutablePlanCursor(handle, out var cursor);
            var pool = new int[cursor.CandidateCount];
            HtnNative.ExecutablePlanCandidates(handle, pool, pool.Length, out _);
            return pool;
        }

        private static IReadOnlyList<NativeDecomposition> ReadRecords(IntPtr handle, int[] pool)
        {
            HtnNative.ExecutablePlanCursor(handle, out var cursor);
            var records = new HtnNativeRecord[cursor.RecordCount];
            HtnNative.ExecutablePlanRecords(handle, records, records.Length, out _);
            var list = new NativeDecomposition[records.Length];
            for (var i = 0; i < records.Length; i++)
            {
                var r = records[i];
                list[i] = new NativeDecomposition(r.Method, r.Compound, r.Start, r.End, r.Depth, Candidates(pool, r), r.FailedCount);
            }

            return new ReadOnlyCollection<NativeDecomposition>(list);
        }

        // The candidates of a record: its slice of the plan's pool.
        private static int[] Candidates(int[] pool, HtnNativeRecord record)
        {
            var candidates = new int[record.CandidateCount];
            Array.Copy(pool, record.CandidateStart, candidates, 0, record.CandidateCount);
            return candidates;
        }

        private NativeExecutablePlan Moved(Func<IntPtr, int> move)
        {
            var copy = HtnNative.ExecutablePlanCopy(Handle);
            _domain.Retain();
            var moved = new NativeExecutablePlan(this, copy);
            var status = move(copy);
            if (status < 0)
            {
                var failure = moved.LastError(status);
                moved.Dispose();
                throw failure;
            }

            moved.ReadCursor();
            return moved;
        }

        private void ReadCursor()
        {
            HtnNative.ExecutablePlanCursor(_handle, out var cursor);
            ExecutedCount = cursor.ExecutedCount;
            CurrentStarted = cursor.CurrentStarted != 0;
            Current = cursor.Current;
        }

        private Exception LastError(int status)
        {
            var handle = _handle;
            HtnNative.ExecutablePlanLastError(handle, out var error);
            var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.ExecutablePlanLastErrorMessage(handle, buffer, capacity, out length));
            return NativeErrors.ForStatus(status, error, message, _domain, null);
        }
    }
}
