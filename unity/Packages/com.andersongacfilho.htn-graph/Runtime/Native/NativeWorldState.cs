namespace HtnGraph.Native
{
    using System;
    using HtnGraph.World;

    /// <summary>
    /// A world state in the native core, one slot per key of its domain, every key missing at first.
    /// Creating it freezes the domain. Single owner; dispose it before its domain.
    /// </summary>
    public sealed class NativeWorldState : IDisposable
    {
        private readonly NativeDomain _domain;
        private IntPtr _handle;

        /// <summary>Creates an empty state for <paramref name="domain"/>.</summary>
        /// <param name="domain">The domain whose keys the state holds.</param>
        public NativeWorldState(NativeDomain domain)
        {
            _domain = domain ?? throw new ArgumentNullException(nameof(domain));
            _handle = HtnNative.StateCreate(domain.Retain());
            if (_handle == IntPtr.Zero)
            {
                domain.Release();
                throw new OutOfMemoryException("The native HTN core is out of memory.");
            }
        }

        internal IntPtr Handle => _handle != IntPtr.Zero ? _handle : throw new ObjectDisposedException(nameof(NativeWorldState));

        /// <summary>Writes a value.</summary>
        /// <param name="key">Key id.</param>
        /// <param name="value">Bool, Int or Float value.</param>
        /// <exception cref="NotSupportedException">The value is a String.</exception>
        public void Set(int key, WorldValue value)
        {
            var native = NativeValues.ToNative(value);
            var status = HtnNative.StateSet(Handle, key, ref native);
            if (status < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown key id for this domain.");
            }
        }

        /// <summary>Reads a value; false when the key is missing.</summary>
        /// <param name="key">Key id.</param>
        /// <param name="value">The value, or default when missing.</param>
        /// <returns>True when the key has a value.</returns>
        public bool TryGet(int key, out WorldValue value)
        {
            return new NativeStateView(Handle).TryGet(key, out value);
        }

        /// <summary>Destroys the native state.</summary>
        public void Dispose()
        {
            if (_handle == IntPtr.Zero)
            {
                return;
            }

            HtnNative.StateDestroy(_handle);
            _handle = IntPtr.Zero;
            _domain.Release();
        }
    }
}
