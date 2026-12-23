namespace HtnGraph.Native
{
    using System;
    using HtnGraph.World;

    /// <summary>
    /// Read-only view of the state a free-logic constraint evaluates (the planner's simulated state,
    /// or the state given to a <see cref="NativeWorldState"/> evaluation), valid only during the call
    /// that received it.
    /// </summary>
    public readonly struct NativeStateView
    {
        private readonly IntPtr _state;

        internal NativeStateView(IntPtr state)
        {
            _state = state;
        }

        /// <summary>The native state handle.</summary>
        internal IntPtr Handle => _state;

        /// <summary>
        /// Reads the value of an interned key; false when the key is missing. Reading a String
        /// allocates its managed text.
        /// </summary>
        /// <param name="key">A key id from <see cref="NativeDomain.InternKey"/>.</param>
        /// <param name="value">The value, or default when missing.</param>
        /// <returns>True when the key has a value.</returns>
        public bool TryGet(int key, out WorldValue value)
        {
            if (HtnNative.StateGet(_state, key, out var native) == 1)
            {
                value = NativeValues.FromNative(native, _state);
                return true;
            }

            value = default;
            return false;
        }

        /// <summary>
        /// Reads the value of a key by name in the state's own domain; false when the domain has no
        /// such key or the key is missing. Unlike key ids, names stay valid when another domain
        /// includes the one that registered the logic.
        /// </summary>
        /// <param name="key">The key name.</param>
        /// <param name="value">The value, or default when missing.</param>
        /// <returns>True when the key has a value.</returns>
        public bool TryGet(string key, out WorldValue value)
        {
            if (HtnNative.StateFindKey(_state, NativeValues.Utf8(key), out var id) == 1)
            {
                return TryGet(id, out value);
            }

            value = default;
            return false;
        }

        /// <summary>True when the key holds the Bool <paramref name="expected"/>.</summary>
        /// <param name="key">A key id from <see cref="NativeDomain.InternKey"/>.</param>
        /// <param name="expected">The expected Bool.</param>
        /// <returns>False for a missing key or a value of another kind.</returns>
        public bool IsBool(int key, bool expected)
        {
            return HtnNative.StateGet(_state, key, out var native) == 1
                && native.Kind == (int)WorldValueKind.Bool
                && (native.Int != 0) == expected;
        }
    }
}
