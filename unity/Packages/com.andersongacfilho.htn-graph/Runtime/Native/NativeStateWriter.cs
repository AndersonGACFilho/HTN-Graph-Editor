namespace HtnGraph.Native
{
    using System;
    using HtnGraph.World;

    /// <summary>
    /// Write handle a free-logic effect set receives: reads and writes the state being changed (the
    /// planner's simulated state, or the state given to <see cref="NativeWorldState.ApplyEffectSet"/>)
    /// through its only write path, so a trial undoes the writes. Valid only during the call that
    /// received it; afterwards every member throws <see cref="InvalidOperationException"/>.
    /// </summary>
    public readonly struct NativeStateWriter
    {
        private readonly IntPtr _state;
        private readonly NativeCallScope _scope;
        private readonly long _token;

        internal NativeStateWriter(IntPtr state, NativeCallScope scope, long token)
        {
            _state = state;
            _scope = scope;
            _token = token;
        }

        /// <summary>The native state handle, while the call lasts.</summary>
        internal IntPtr Handle => _scope != null && _scope.IsCurrent(_token)
            ? _state
            : throw new InvalidOperationException("A NativeStateWriter is valid only during the free-logic call that received it.");

        /// <summary>Reads a key; false when it is missing. Reading a String allocates its text.</summary>
        /// <param name="key">Key id.</param>
        /// <param name="value">The value, or default when missing.</param>
        /// <returns>Whether the key has a value.</returns>
        public bool TryGet(int key, out WorldValue value)
        {
            return new NativeStateView(Handle).TryGet(key, out value);
        }

        /// <summary>Writes a value (a String is interned by the state).</summary>
        /// <param name="key">Key id.</param>
        /// <param name="value">The value.</param>
        /// <exception cref="ArgumentOutOfRangeException">The key id is not a key of the domain.</exception>
        public void Set(int key, WorldValue value)
        {
            var handle = Handle;
            int status;
            if (value.Kind == WorldValueKind.String)
            {
                status = HtnNative.StateSetString(handle, key, NativeValues.Utf8(value.AsString()));
            }
            else
            {
                var native = NativeValues.ToNative(value, -1);
                status = HtnNative.StateSet(handle, key, ref native);
            }

            if (status == (int)HtnNativeStatus.Argument)
            {
                throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown key id for this domain.");
            }

            if (status < 0)
            {
                HtnNative.StateLastError(handle, out var error);
                var message = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                    => HtnNative.StateLastErrorMessage(handle, buffer, capacity, out length));
                throw NativeErrors.ForStatus(status, error, message, null, null);
            }
        }
    }
}
