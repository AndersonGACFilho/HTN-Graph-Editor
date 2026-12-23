namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.ExceptionServices;
    using System.Runtime.InteropServices;

    /// <summary>
    /// A method selection strategy in the native core (#64): orders the feasible methods of a compound of
    /// a <see cref="NativeDomain"/> as the C# core's <c>IMethodSelectionStrategy</c> does. Not bound to a
    /// domain; single owner, one ordering call at a time. The planner calls strategies itself from #65 on.
    /// </summary>
    public abstract class NativeStrategy : IDisposable
    {
        private const int InitialCapacity = 8;

        private readonly PlanCallSink _sink = new PlanCallSink();
        private GCHandle _sinkHandle;
        private IntPtr _handle;
        private int[] _input = new int[InitialCapacity];
        private int[] _output = new int[InitialCapacity];
        private double[] _values = new double[InitialCapacity];

        /// <summary>Takes ownership of a native strategy handle.</summary>
        /// <param name="handle">The handle; IntPtr.Zero means the native side was out of memory.</param>
        /// <exception cref="OutOfMemoryException">The handle is IntPtr.Zero.</exception>
        private protected NativeStrategy(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
            {
                throw new OutOfMemoryException("The native HTN core is out of memory.");
            }

            _handle = handle;
            _sinkHandle = GCHandle.Alloc(_sink);
        }

        /// <summary>The native handle.</summary>
        internal IntPtr Handle => _handle != IntPtr.Zero ? _handle : throw new ObjectDisposedException(GetType().Name);

        /// <summary>
        /// Returns the feasible methods in the order the planner must try them: a permutation of
        /// <paramref name="feasibleMethods"/> (method indices of the state's domain, in port order).
        /// </summary>
        /// <param name="state">The simulated state, never written; its domain names the methods.</param>
        /// <param name="compound">The compound being decomposed.</param>
        /// <param name="feasibleMethods">Method indices whose preconditions and invariants hold, in port order.</param>
        /// <param name="depth">Decomposition depth of the compound; 0 for a root.</param>
        /// <returns>A new array with the method indices in order.</returns>
        /// <exception cref="ArgumentNullException">state or feasibleMethods is null.</exception>
        /// <exception cref="ArgumentException">An index is not a compound or method of the domain.</exception>
        /// <exception cref="InvalidOperationException">A score is NaN.</exception>
        /// <exception cref="KeyNotFoundException">A key score's key is missing.</exception>
        /// <exception cref="WorldValueException">A key score's key is not a number.</exception>
        /// <exception cref="MethodOrderingException">A managed strategy returned something other than a permutation.</exception>
        /// <remarks>An exception thrown by a managed score or strategy is rethrown unchanged.</remarks>
        public IReadOnlyList<int> OrderMethods(NativeWorldState state, int compound, IReadOnlyList<int> feasibleMethods, int depth)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (feasibleMethods == null)
            {
                throw new ArgumentNullException(nameof(feasibleMethods));
            }

            var handle = Handle;
            var count = feasibleMethods.Count;
            if (_input.Length < count)
            {
                _input = new int[count];
                _output = new int[count];
            }

            for (var i = 0; i < count; i++)
            {
                _input[i] = feasibleMethods[i];
            }

            var domain = state.Domain;
            _sink.Domain = domain;
            int status;
            try
            {
                status = HtnNative.StrategyOrder(handle, domain.Handle, state.Handle, compound, _input, count, depth, GCHandle.ToIntPtr(_sinkHandle), _output);
            }
            finally
            {
                _sink.Domain = null;
            }

            var captured = _sink.Take();
            if (status < 0)
            {
                HtnNative.StrategyLastError(handle, out var error);
                var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                    => HtnNative.StrategyLastErrorMessage(handle, buffer, capacity, out length));
                var exception = NativeErrors.ForStatus(status, error, message, domain, captured);
                if (exception == captured)
                {
                    ExceptionDispatchInfo.Capture(captured).Throw();
                }

                throw exception;
            }

            var ordered = new int[count];
            Array.Copy(_output, ordered, count);
            return ordered;
        }

        /// <summary>Destroys the native strategy.</summary>
        public void Dispose()
        {
            if (_handle == IntPtr.Zero)
            {
                return;
            }

            HtnNative.StrategyDestroy(_handle);
            _handle = IntPtr.Zero;
            _sinkHandle.Free();
            ReleaseRegistrations();
        }

        /// <summary>Frees the managed registrations the native strategy called; runs once, after the handle is destroyed.</summary>
        private protected virtual void ReleaseRegistrations()
        {
        }

        /// <summary>Throws the exception of a failed native call on this strategy (not an ordering call).</summary>
        private protected void ThrowIfFailed(int status)
        {
            if (status >= 0)
            {
                return;
            }

            var handle = Handle;
            HtnNative.StrategyLastError(handle, out var error);
            var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                => HtnNative.StrategyLastErrorMessage(handle, buffer, capacity, out length));
            throw NativeErrors.ForStatus(status, error, message, null, null);
        }

        /// <summary>Reads diagnostics (draws or scores) through a native copy call.</summary>
        private protected IReadOnlyList<double> ReadValues(Func<IntPtr, double[], int, (int Status, int Count)> copy)
        {
            var handle = Handle;
            var (status, count) = copy(handle, _values, _values.Length);
            if (status == (int)HtnNativeStatus.Capacity)
            {
                _values = new double[count];
                (status, count) = copy(handle, _values, _values.Length);
            }

            ThrowIfFailed(status);
            var values = new double[count];
            Array.Copy(_values, values, count);
            return values;
        }
    }
}
