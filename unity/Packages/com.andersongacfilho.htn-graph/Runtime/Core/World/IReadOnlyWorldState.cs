namespace HtnGraph.World
{
    using System;
    using System.Collections.Generic;

    /// <summary>Read access to a world state.</summary>
    public interface IReadOnlyWorldState
    {
        /// <summary>Number of keys present.</summary>
        int Count { get; }

        /// <summary>
        /// Counter incremented by every write and by every rollback that undoes at least one write.
        /// </summary>
        long Version { get; }

        /// <summary>Whether the key is present.</summary>
        /// <param name="key">The key.</param>
        /// <returns>Whether the key is present.</returns>
        /// <exception cref="ArgumentNullException">key is null.</exception>
        bool ContainsKey(string key);

        /// <summary>Gets the value of a key; false when the key is absent.</summary>
        /// <param name="key">The key.</param>
        /// <param name="value">The value, or default when the key is absent.</param>
        /// <returns>Whether the key is present.</returns>
        /// <exception cref="ArgumentNullException">key is null.</exception>
        bool TryGetValue(string key, out WorldValue value);

        /// <summary>Gets the value of a present key.</summary>
        /// <param name="key">The key.</param>
        /// <exception cref="ArgumentNullException">key is null.</exception>
        /// <exception cref="KeyNotFoundException">The key is absent.</exception>
        WorldValue this[string key] { get; }

        /// <summary>
        /// Snapshot of the entries ordered by key (ordinal); intended for logs, tests and tools.
        /// </summary>
        /// <returns>A new list of the entries.</returns>
        IReadOnlyList<KeyValuePair<string, WorldValue>> GetEntries();

        /// <summary>Whether both states hold the same keys with strictly equal values.</summary>
        /// <param name="other">The state to compare with; null gives false.</param>
        /// <returns>Whether the contents are equal.</returns>
        bool ContentEquals(IReadOnlyWorldState other);

        /// <summary>Returns an independent mutable copy with no open trial.</summary>
        /// <returns>The copy, with Version 0.</returns>
        WorldState Copy();
    }
}
