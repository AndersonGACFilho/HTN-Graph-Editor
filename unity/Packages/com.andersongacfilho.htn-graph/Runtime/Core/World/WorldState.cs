namespace HtnGraph.World
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>Mutable world state with an undo log for nested trials.</summary>
    public sealed class WorldState : IReadOnlyWorldState
    {
        private readonly Dictionary<string, WorldValue> _values;
        private readonly List<LogEntry> _log = new List<LogEntry>();
        private readonly List<TrialFrame> _frames = new List<TrialFrame>();
        private long _nextTrialId = 1;

        /// <summary>Creates an empty state.</summary>
        public WorldState()
        {
            _values = new Dictionary<string, WorldValue>(StringComparer.Ordinal);
        }

        /// <summary>Creates a state holding the given entries.</summary>
        /// <param name="entries">The entries, written in order with Set.</param>
        /// <exception cref="ArgumentNullException">entries is null, or an entry has a null key.</exception>
        /// <exception cref="ArgumentException">Two entries share a key.</exception>
        public WorldState(IEnumerable<KeyValuePair<string, WorldValue>> entries)
            : this()
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            foreach (var entry in entries)
            {
                RequireKey(entry.Key);
                if (_values.ContainsKey(entry.Key))
                {
                    throw new ArgumentException("Duplicate world state key '" + entry.Key + "'", nameof(entries));
                }

                Set(entry.Key, entry.Value);
            }
        }

        private WorldState(Dictionary<string, WorldValue> values)
        {
            _values = new Dictionary<string, WorldValue>(values, StringComparer.Ordinal);
        }

        /// <inheritdoc/>
        public int Count => _values.Count;

        /// <inheritdoc/>
        public long Version { get; private set; }

        /// <summary>Number of trials currently open.</summary>
        public int TrialDepth => _frames.Count;

        /// <inheritdoc/>
        public WorldValue this[string key]
        {
            get
            {
                RequireKey(key);
                if (!_values.TryGetValue(key, out var value))
                {
                    throw new KeyNotFoundException("World state has no key '" + key + "'");
                }

                return value;
            }
        }

        /// <inheritdoc/>
        public bool ContainsKey(string key)
        {
            RequireKey(key);
            return _values.ContainsKey(key);
        }

        /// <inheritdoc/>
        public bool TryGetValue(string key, out WorldValue value)
        {
            RequireKey(key);
            return _values.TryGetValue(key, out value);
        }

        /// <summary>Writes a value; the only way to change the state. Logged while a trial is open.</summary>
        /// <param name="key">The key.</param>
        /// <param name="value">The value.</param>
        /// <exception cref="ArgumentNullException">key is null.</exception>
        public void Set(string key, WorldValue value)
        {
            RequireKey(key);
            if (_frames.Count > 0)
            {
                var existed = _values.TryGetValue(key, out var previous);
                _log.Add(new LogEntry(key, previous, existed));
            }

            _values[key] = value;
            Version++;
        }

        /// <summary>Opens a nested trial; dispose it to roll back unless committed.</summary>
        /// <returns>The handle of the new trial.</returns>
        public TrialScope BeginTrial()
        {
            var id = _nextTrialId++;
            _frames.Add(new TrialFrame(id, _log.Count, false));
            return new TrialScope(this, id);
        }

        /// <inheritdoc/>
        public IReadOnlyList<KeyValuePair<string, WorldValue>> GetEntries()
        {
            var entries = new List<KeyValuePair<string, WorldValue>>(_values);
            entries.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key)); // hook-allow: csharp-conventions keys are unique, a total order
            return entries;
        }

        /// <inheritdoc/>
        public bool ContentEquals(IReadOnlyWorldState other)
        {
            if (other == null || other.Count != _values.Count)
            {
                return false;
            }

            foreach (var entry in _values)
            {
                if (!other.TryGetValue(entry.Key, out var value) || !entry.Value.Equals(value))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc/>
        public WorldState Copy()
        {
            return new WorldState(_values);
        }

        /// <summary>Text "WorldState(key: value, ...)" with keys in ordinal order.</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            var text = new StringBuilder("WorldState(");
            var first = true;
            foreach (var entry in GetEntries())
            {
                if (!first)
                {
                    text.Append(", ");
                }

                text.Append(entry.Key).Append(": ").Append(entry.Value.ToString());
                first = false;
            }

            return text.Append(')').ToString();
        }

        internal bool IsTrialOpen(long id)
        {
            return FindFrame(id) >= 0;
        }

        internal void CommitTrial(long id)
        {
            var index = FindFrame(id);
            if (index < 0)
            {
                throw new InvalidOperationException("The trial is not open");
            }

            var frame = _frames[index];
            _frames[index] = new TrialFrame(frame.Id, frame.Checkpoint, true);
        }

        internal void DisposeTrial(long id)
        {
            var index = FindFrame(id);
            if (index < 0)
            {
                return;
            }

            if (index != _frames.Count - 1)
            {
                throw new InvalidOperationException("Trials must be disposed in reverse order of creation");
            }

            var frame = _frames[index];
            _frames.RemoveAt(index);
            if (!frame.IsCommitted && _log.Count > frame.Checkpoint)
            {
                for (var i = _log.Count - 1; i >= frame.Checkpoint; i--)
                {
                    var entry = _log[i];
                    if (entry.Existed)
                    {
                        _values[entry.Key] = entry.Previous;
                    }
                    else
                    {
                        _values.Remove(entry.Key);
                    }
                }

                _log.RemoveRange(frame.Checkpoint, _log.Count - frame.Checkpoint);
                Version++;
            }

            if (_frames.Count == 0)
            {
                _log.Clear();
            }
        }

        private static void RequireKey(string key)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }
        }

        private int FindFrame(long id)
        {
            for (var i = _frames.Count - 1; i >= 0; i--)
            {
                if (_frames[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        private readonly struct LogEntry
        {
            public LogEntry(string key, WorldValue previous, bool existed)
            {
                Key = key;
                Previous = previous;
                Existed = existed;
            }

            public string Key { get; }

            public WorldValue Previous { get; }

            public bool Existed { get; }
        }

        private readonly struct TrialFrame
        {
            public TrialFrame(long id, int checkpoint, bool isCommitted)
            {
                Id = id;
                Checkpoint = checkpoint;
                IsCommitted = isCommitted;
            }

            public long Id { get; }

            public int Checkpoint { get; }

            public bool IsCommitted { get; }
        }
    }
}
