namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;

    /// <summary>
    /// The managed free-logic registrations of one native domain, kept alive while that domain or a
    /// domain that included it lives (an included domain's logic is shared, not copied). Reference
    /// counted: the handles are freed when the last owner releases them.
    /// </summary>
    internal sealed class FreeLogicHandles
    {
        private readonly List<GCHandle> _handles = new List<GCHandle>();
        private int _owners = 1;

        /// <summary>Pins a registration and returns the pointer native code gets as <c>user</c>.</summary>
        public IntPtr Add(object registration)
        {
            var handle = GCHandle.Alloc(registration);
            _handles.Add(handle);
            return GCHandle.ToIntPtr(handle);
        }

        /// <summary>Frees the registration last added (its native call failed).</summary>
        public void RemoveLast()
        {
            var last = _handles.Count - 1;
            _handles[last].Free();
            _handles.RemoveAt(last);
        }

        /// <summary>Adds an owner.</summary>
        public FreeLogicHandles Retain()
        {
            _owners++;
            return this;
        }

        /// <summary>Removes an owner; the last one frees every registration.</summary>
        public void Release()
        {
            _owners--;
            if (_owners > 0)
            {
                return;
            }

            foreach (var handle in _handles)
            {
                handle.Free();
            }

            _handles.Clear();
        }
    }
}
