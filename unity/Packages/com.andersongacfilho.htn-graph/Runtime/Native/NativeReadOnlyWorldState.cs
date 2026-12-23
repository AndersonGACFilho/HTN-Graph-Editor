namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.World;

    /// <summary>
    /// The C# core's read-only state interface over a native state handed to a managed score or strategy:
    /// the planner's simulated state during one call. Using it after that call throws, so a view kept by
    /// managed code never touches freed native memory.
    /// </summary>
    internal sealed class NativeReadOnlyWorldState : IReadOnlyWorldState
    {
        private readonly NativeDomain _domain;
        private IntPtr _state;

        public NativeReadOnlyWorldState(NativeDomain domain, IntPtr state)
        {
            _domain = domain;
            _state = state;
        }

        /// <inheritdoc/>
        public int Count => HtnNative.StateCount(Live());

        /// <inheritdoc/>
        public long Version
        {
            get
            {
                HtnNative.StateVersion(Live(), out var version);
                return version;
            }
        }

        /// <inheritdoc/>
        public WorldValue this[string key] => TryGetValue(key, out var value)
            ? value
            : throw new KeyNotFoundException("World state has no key '" + key + "'");

        /// <summary>Ends the call: every later use throws.</summary>
        public void Invalidate()
        {
            _state = IntPtr.Zero;
        }

        /// <inheritdoc/>
        public bool ContainsKey(string key)
        {
            return TryGetValue(key, out _);
        }

        /// <inheritdoc/>
        public bool TryGetValue(string key, out WorldValue value)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            return new NativeStateView(Live()).TryGet(key, out value);
        }

        /// <inheritdoc/>
        public IReadOnlyList<KeyValuePair<string, WorldValue>> GetEntries()
        {
            var view = new NativeStateView(Live());
            var entries = new List<KeyValuePair<string, WorldValue>>();
            for (var key = 0; key < _domain.KeyCount; key++)
            {
                if (view.TryGet(key, out var value))
                {
                    entries.Add(new KeyValuePair<string, WorldValue>(_domain.KeyName(key), value));
                }
            }

            return entries.OrderBy(entry => entry.Key, StringComparer.Ordinal).ToList();
        }

        /// <inheritdoc/>
        public bool ContentEquals(IReadOnlyWorldState other)
        {
            if (other == null || other.Count != Count)
            {
                return false;
            }

            foreach (var entry in GetEntries())
            {
                if (!other.TryGetValue(entry.Key, out var value) || !value.Equals(entry.Value))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc/>
        public WorldState Copy()
        {
            return new WorldState(GetEntries());
        }

        private IntPtr Live()
        {
            return _state != IntPtr.Zero
                ? _state
                : throw new InvalidOperationException("The native state view is valid only during the call that received it.");
        }
    }
}
