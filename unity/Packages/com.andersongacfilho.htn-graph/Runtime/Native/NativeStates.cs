namespace HtnGraph.Native
{
    using System;
    using HtnGraph.World;

    /// <summary>Copies between C# core states (keyed by name) and native states (keyed by id).</summary>
    internal static class NativeStates
    {
        /// <summary>A native state of <paramref name="domain"/> with the entries of <paramref name="state"/> whose keys the domain knows.</summary>
        /// <param name="domain">The native domain.</param>
        /// <param name="state">The C# core state.</param>
        /// <returns>The native state; the caller disposes it.</returns>
        /// <remarks>A key no condition or effect of the domain names cannot change a plan or its validation.</remarks>
        public static NativeWorldState ToNative(NativeDomain domain, IReadOnlyWorldState state)
        {
            var native = new NativeWorldState(domain);
            try
            {
                foreach (var entry in state.GetEntries())
                {
                    if (domain.TryGetKey(entry.Key, out var key))
                    {
                        native.Set(key, entry.Value);
                    }
                }
            }
            catch
            {
                native.Dispose();
                throw;
            }

            return native;
        }

        /// <summary>
        /// A C# core state with the values of the native state <paramref name="state"/> (a read-only handle of a
        /// state of <paramref name="domain"/>) written over a copy of <paramref name="input"/> (or over an empty
        /// state), so keys the domain does not know keep their input values.
        /// </summary>
        /// <param name="domain">The native domain.</param>
        /// <param name="state">The native state handle.</param>
        /// <param name="input">The state the native one was made from, or null.</param>
        /// <returns>The copy.</returns>
        public static WorldState ToManaged(NativeDomain domain, IntPtr state, IReadOnlyWorldState input)
        {
            var managed = input?.Copy() ?? new WorldState();
            for (var key = 0; key < domain.KeyCount; key++)
            {
                if (HtnNative.StateGet(state, key, out var raw) != 1)
                {
                    continue;
                }

                var name = domain.KeyName(key);
                var value = NativeValues.FromNative(raw, state);
                if (!managed.TryGetValue(name, out var current) || !current.Equals(value))
                {
                    managed.Set(name, value);
                }
            }

            return managed;
        }
    }
}
