namespace HtnGraph.Cost
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.World;

    /// <summary>Reusable read-only copy of the objective keys of a state, taken before effects apply.</summary>
    internal sealed class ObjectiveSnapshot : IReadOnlyWorldState
    {
        private readonly IReadOnlyList<string> _keys;
        private readonly WorldValue[] _values;
        private readonly bool[] _present;

        public ObjectiveSnapshot(IReadOnlyList<string> keys)
        {
            _keys = keys;
            _values = new WorldValue[keys.Count];
            _present = new bool[keys.Count];
        }

        public int Count
        {
            get
            {
                var count = 0;
                foreach (var present in _present)
                {
                    count += present ? 1 : 0;
                }

                return count;
            }
        }

        public long Version => 0;

        public WorldValue this[string key]
        {
            get
            {
                if (!TryGetValue(key, out var value))
                {
                    throw new KeyNotFoundException("World state has no key '" + key + "'");
                }

                return value;
            }
        }

        /// <summary>Captures the current values of the keys; reuses the buffers.</summary>
        public void Capture(IReadOnlyWorldState state)
        {
            for (var i = 0; i < _keys.Count; i++)
            {
                _present[i] = state.TryGetValue(_keys[i], out _values[i]);
            }
        }

        public bool ContainsKey(string key)
        {
            return TryGetValue(key, out _);
        }

        public bool TryGetValue(string key, out WorldValue value)
        {
            for (var i = 0; i < _keys.Count; i++)
            {
                if (_present[i] && string.Equals(_keys[i], key, StringComparison.Ordinal))
                {
                    value = _values[i];
                    return true;
                }
            }

            value = default;
            return false;
        }

        public IReadOnlyList<KeyValuePair<string, WorldValue>> GetEntries()
        {
            return Copy().GetEntries();
        }

        public bool ContentEquals(IReadOnlyWorldState other)
        {
            return Copy().ContentEquals(other);
        }

        public WorldState Copy()
        {
            var copy = new WorldState();
            for (var i = 0; i < _keys.Count; i++)
            {
                if (_present[i])
                {
                    copy.Set(_keys[i], _values[i]);
                }
            }

            return copy;
        }
    }
}
