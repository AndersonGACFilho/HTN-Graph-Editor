namespace HtnGraph.Native
{
    /// <summary>
    /// Tracks the free-logic call a state handle was given for, so a <see cref="NativeStateWriter"/>
    /// kept after its call returned refuses to touch native memory. Calls may nest; one scope per
    /// registration, allocated once.
    /// </summary>
    internal sealed class NativeCallScope
    {
        private long _next;
        private long _current;

        /// <summary>Starts a call and returns its token; <paramref name="previous"/> restores the outer call.</summary>
        public long Enter(out long previous)
        {
            previous = _current;
            _current = ++_next;
            return _current;
        }

        /// <summary>Ends the innermost call.</summary>
        public void Exit(long previous)
        {
            _current = previous;
        }

        /// <summary>Whether <paramref name="token"/> is the call in progress.</summary>
        public bool IsCurrent(long token)
        {
            return token != 0 && token == _current;
        }
    }
}
