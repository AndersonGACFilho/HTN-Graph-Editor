namespace HtnGraph.World
{
    using System;

    /// <summary>Handle of one open trial; Dispose rolls back its writes unless Commit was called.</summary>
    public readonly struct TrialScope : IDisposable
    {
        private readonly WorldState _state;
        private readonly long _id;

        internal TrialScope(WorldState state, long id)
        {
            _state = state;
            _id = id;
        }

        /// <summary>Whether this handle refers to a trial that is still open.</summary>
        public bool IsOpen => _state != null && _state.IsTrialOpen(_id);

        /// <summary>Keeps the writes made inside this trial when it is disposed.</summary>
        /// <exception cref="InvalidOperationException">
        /// The trial is not open (disposed, or a default handle).
        /// </exception>
        public void Commit()
        {
            if (_state == null)
            {
                throw new InvalidOperationException("The trial is not open");
            }

            _state.CommitTrial(_id);
        }

        /// <summary>
        /// Closes the trial, rolling back its writes unless committed. No-op if already closed.
        /// </summary>
        /// <exception cref="InvalidOperationException">A trial opened after this one is still open.</exception>
        public void Dispose()
        {
            _state?.DisposeTrial(_id);
        }
    }
}
