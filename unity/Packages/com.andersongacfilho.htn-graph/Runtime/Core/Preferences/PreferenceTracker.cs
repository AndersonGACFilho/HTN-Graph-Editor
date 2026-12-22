namespace HtnGraph.Preferences
{
    using System;
    using HtnGraph.Cost;
    using HtnGraph.Events;
    using HtnGraph.World;

    /// <summary>
    /// Per-agent current preference, re-evaluated from a swappable source. It re-evaluates when its
    /// signals change; the owner calls Refresh when the blackboard changes. A change never touches
    /// the plan in progress.
    /// </summary>
    public sealed class PreferenceTracker : ICurrentPreference, IDisposable
    {
        private readonly ObjectiveSet _objectives;
        private readonly IReadOnlyWorldState _blackboard;
        private IDisposable _signalSubscription;

        /// <summary>Validates the source and evaluates it once.</summary>
        /// <param name="source">The source.</param>
        /// <param name="objectives">The objective set.</param>
        /// <param name="blackboard">The agent's live blackboard.</param>
        /// <param name="signals">The external signals; changes re-evaluate the tracker.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">The source cannot be resolved against the objectives.</exception>
        public PreferenceTracker(IPreferenceSource source, ObjectiveSet objectives, IReadOnlyWorldState blackboard, ExternalSignals signals)
        {
            _objectives = objectives ?? throw new ArgumentNullException(nameof(objectives));
            _blackboard = blackboard ?? throw new ArgumentNullException(nameof(blackboard));
            Signals = signals ?? throw new ArgumentNullException(nameof(signals));
            (source ?? throw new ArgumentNullException(nameof(source))).Validate(objectives);
            Source = source;
            var decision = Evaluate();
            Weights = decision.Weights;
            Reason = decision.Reason;
            _signalSubscription = signals.Changed.Subscribe(_ => Refresh());
        }

        /// <summary>Weights from the last evaluation.</summary>
        public PreferenceWeights Weights { get; private set; }

        /// <summary>Reason of the last evaluation.</summary>
        public string Reason { get; private set; }

        /// <summary>The current source.</summary>
        public IPreferenceSource Source { get; private set; }

        /// <summary>The external signals.</summary>
        public ExternalSignals Signals { get; }

        /// <summary>Raised after an evaluation that changed the weights.</summary>
        public HtnEvent<PreferenceChange> PreferenceChanged { get; } = new HtnEvent<PreferenceChange>();

        /// <summary>Re-evaluates the source against the current blackboard and signals.</summary>
        public void Refresh()
        {
            Apply(Evaluate());
        }

        /// <summary>Validates and installs another source, then re-evaluates.</summary>
        /// <param name="source">The new source.</param>
        /// <exception cref="ArgumentNullException">source is null.</exception>
        /// <exception cref="ArgumentException">The source cannot be resolved against the objectives.</exception>
        public void SetSource(IPreferenceSource source)
        {
            (source ?? throw new ArgumentNullException(nameof(source))).Validate(_objectives);
            Source = source;
            Refresh();
        }

        /// <summary>Releases the subscription to the signals.</summary>
        public void Dispose()
        {
            _signalSubscription?.Dispose();
            _signalSubscription = null;
        }

        private PreferenceDecision Evaluate()
        {
            return Source.Evaluate(new PreferenceContext(_blackboard, Signals), _objectives);
        }

        private void Apply(PreferenceDecision decision)
        {
            var previous = Weights;
            Reason = decision.Reason;
            if (previous.Equals(decision.Weights))
            {
                return;
            }

            Weights = decision.Weights;
            if (PreferenceChanged.HasSubscribers)
            {
                PreferenceChanged.Invoke(new PreferenceChange(previous, Weights, Source.Name, Reason));
            }
        }
    }
}
