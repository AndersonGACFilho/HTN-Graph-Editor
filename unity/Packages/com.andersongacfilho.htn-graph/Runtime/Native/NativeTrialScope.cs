namespace HtnGraph.Native
{
    using System;

    /// <summary>
    /// Handle of one open trial of a <see cref="NativeWorldState"/>, as <c>TrialScope</c> is for the
    /// C# state: Dispose rolls back the trial's writes unless Commit was called. The open and
    /// committed flags live in the native state, so copies of a handle behave identically.
    /// </summary>
    public readonly struct NativeTrialScope : IDisposable
    {
        private readonly NativeWorldState _state;
        private readonly long _id;

        internal NativeTrialScope(NativeWorldState state, long id)
        {
            _state = state;
            _id = id;
        }

        /// <summary>Whether this handle refers to a trial that is still open.</summary>
        public bool IsOpen => _state != null && HtnNative.StateTrialOpen(_state.Handle, _id) == 1;

        /// <summary>Keeps the writes made inside this trial when it is disposed.</summary>
        /// <exception cref="InvalidOperationException">The trial is not open (disposed, or a default handle).</exception>
        public void Commit()
        {
            if (_state == null)
            {
                throw new InvalidOperationException("The trial is not open");
            }

            _state.ThrowIfFailed(HtnNative.StateCommitTrial(_state.Handle, _id));
        }

        /// <summary>Closes the trial, rolling back its writes unless committed. No-op if already closed.</summary>
        /// <exception cref="InvalidOperationException">A trial opened after this one is still open.</exception>
        public void Dispose()
        {
            _state?.ThrowIfFailed(HtnNative.StateCloseTrial(_state.Handle, _id));
        }
    }
}
